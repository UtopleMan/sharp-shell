using Sharp.Shell.Commands;
using Sharp.Shell.Execution;
using Sharp.Shell.Tests.Support;
using Xunit;

namespace Sharp.Shell.Tests;

public class BackgroundCommandAppletTests
{
    private readonly FakeBackgroundCommandTable table = new();

    [Fact]
    public void PsWithNoBackgroundCommandsSaysSo()
    {
        Assert.Equal("no background commands\n", Run("ps").Stdout);
    }

    [Fact]
    public void PsListsEachCommandWithItsStateElapsedDescriptionCommandAndLog()
    {
        table.Rows.Add(new BackgroundCommandRow(1, "running", TimeSpan.FromSeconds(75), "dev server", "npm run dev", "/s/bash-1.log"));
        table.Rows.Add(new BackgroundCommandRow(2, "exited 3", TimeSpan.FromSeconds(4), "tests", "dotnet test", "/s/bash-2.log"));

        string listing = Run("ps").Stdout;

        Assert.Contains("1  running   1m15s  dev server  npm run dev  /s/bash-1.log\n", listing);
        Assert.Contains("2  exited 3  4s     tests       dotnet test  /s/bash-2.log\n", listing);
    }

    [Fact]
    public void PsClipsALongCommand()
    {
        table.Rows.Add(new BackgroundCommandRow(1, "running", TimeSpan.Zero, "d", new string('x', 100), "/s/bash-1.log"));

        string listing = Run("ps").Stdout;

        Assert.Contains(new string('x', 39) + "…", listing);
        Assert.DoesNotContain(new string('x', 41), listing);
    }

    [Fact]
    public void PsComposesWithAPipeline()
    {
        table.Rows.Add(new BackgroundCommandRow(1, "running", TimeSpan.Zero, "a", "sleep 30", "/s/bash-1.log"));
        table.Rows.Add(new BackgroundCommandRow(2, "killed", TimeSpan.Zero, "b", "npm run dev", "/s/bash-2.log"));

        string matched = Run("ps | grep dev").Stdout;

        Assert.Contains("npm run dev", matched);
        Assert.DoesNotContain("sleep 30", matched);
    }

    [Fact]
    public void KillStopsARunningCommand()
    {
        table.Running.Add(1);

        ShellResult result = Run("kill 1");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([1], table.Killed);
    }

    [Fact]
    public void KillAcceptsAJobSpecAndASignal()
    {
        table.Running.Add(1);
        table.Running.Add(2);

        Assert.Equal(0, Run("kill -9 %1").ExitCode);
        Assert.Equal(0, Run("kill -s TERM 2").ExitCode);
        Assert.Equal([1, 2], table.Killed);
    }

    [Fact]
    public void KillOfAnUnknownNumberNamesIt()
    {
        ShellResult result = Run("kill 99");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("no background command 99", result.Stderr);
    }

    [Fact]
    public void KillOfAFinishedCommandSaysItHasFinished()
    {
        table.Finished.Add(1);

        ShellResult result = Run("kill 1");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("background command 1 has finished", result.Stderr);
        Assert.Empty(table.Killed);
    }

    [Fact]
    public void KillZeroReportsARunningCommandWithoutKillingIt()
    {
        table.Running.Add(1);

        ShellResult result = Run("kill -0 1");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("background command 1 is running", result.Stdout);
        Assert.Empty(table.Killed);
    }

    [Fact]
    public void KillZeroReportsAFinishedCommandAsNotRunning()
    {
        table.Finished.Add(1);

        ShellResult result = Run("kill -0 1");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("background command 1 is not running", result.Stdout);
    }

    [Fact]
    public void KillZeroOfAnOperandThatIsNoNumberNamesIt()
    {
        ShellResult result = Run("kill -0 server");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("no background command server", result.Stderr);
    }

    [Fact]
    public void PsShowsHoursAndMinutesForACommandRunningAnHourOrMore()
    {
        table.Rows.Add(new BackgroundCommandRow(1, "running", new TimeSpan(2, 5, 9), "watch", "npm run watch", "/s/bash-1.log"));

        Assert.Contains("  2h05m  ", Run("ps").Stdout);
    }

    [Fact]
    public void KillOfAProcessIdReachesNothing()
    {
        ShellResult result = Run("kill 12345");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("no background command 12345", result.Stderr);
    }

    [Fact]
    public void KillOfEveryProcessReachesNothing()
    {
        table.Running.Add(1);

        Assert.NotEqual(0, Run("kill -9 -1").ExitCode);
        Assert.Empty(table.Killed);
    }

    [Fact]
    public void KillWithNoOperandIsAUsageError()
    {
        Assert.Equal(2, Run("kill").ExitCode);
    }

    // An owned command that refused a flag would hand the line to the native tier, where `kill`
    // reaches every process on the machine. These two own every invocation instead.
    [Theory]
    [InlineData("kill -KILL 1")]
    [InlineData("kill -l")]
    [InlineData("ps aux")]
    [InlineData("ps -ef")]
    public void NoInvocationFallsThroughToTheNativeTier(string commandLine)
    {
        RecordingCommandExecutor external = new();
        using ShellHarness harness = Harness(external);

        harness.Classified(commandLine);

        Assert.Empty(external.Commands);
    }

    [Fact]
    public void KillZeroAndPsDoNotMutateAndKillDoes()
    {
        Assert.False(((IApplet)new PsApplet(table)).MutatesWith([]));
        Assert.False(new KillApplet(table).MutatesWith(["-0", "1"]));
        Assert.True(new KillApplet(table).MutatesWith(["1"]));
    }

    [Fact]
    public void TheDefaultRegistryOwnsPsAndKillOnlyWhenGivenATable()
    {
        Assert.False(AppletRegistry.CreateDefault().TryGet("kill", out _));
        Assert.True(AppletRegistry.CreateDefault(table).TryGet("kill", out _));
        Assert.True(AppletRegistry.CreateDefault(table).TryGet("ps", out _));
    }

    private ShellResult Run(string commandLine)
    {
        using ShellHarness harness = Harness();
        return harness.Run(commandLine);
    }

    private ShellHarness Harness(ICommandExecutor? external = null)
    {
        ShellHarness harness = new(external);
        harness.Add(new PsApplet(table));
        harness.Add(new KillApplet(table));
        return harness;
    }

    private sealed class FakeBackgroundCommandTable : IBackgroundCommandTable
    {
        public List<BackgroundCommandRow> Rows { get; } = [];

        public HashSet<int> Running { get; } = [];

        public HashSet<int> Finished { get; } = [];

        public List<int> Killed { get; } = [];

        public IReadOnlyList<BackgroundCommandRow> List() => Rows;

        public KillAnswer Kill(int number)
        {
            KillAnswer answer = Probe(number);

            if (answer == KillAnswer.Running)
            {
                Running.Remove(number);
                Finished.Add(number);
                Killed.Add(number);
            }

            return answer;
        }

        public KillAnswer Probe(int number) =>
            Running.Contains(number) ? KillAnswer.Running
            : Finished.Contains(number) ? KillAnswer.Finished
            : KillAnswer.NoSuchCommand;
    }
}
