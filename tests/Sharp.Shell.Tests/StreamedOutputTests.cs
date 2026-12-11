using Sharp.Shell.Execution;
using Sharp.Shell.Tests.Support;
using Xunit;

namespace Sharp.Shell.Tests;

public class StreamedOutputTests
{
    [Fact]
    public void StdoutAndStderrReachTheSinkInTheOrderTheyWereWritten()
    {
        using ShellHarness harness = new();
        RecordingOutput sink = new();

        harness.Streamed("echo one; echo two >&2; echo three", sink);

        Assert.Equal(["out:one\n", "err:two\n", "out:three\n"], sink.Chunks);
    }

    [Fact]
    public void AStreamedRunKeepsNoCopyOfItsOutput()
    {
        using ShellHarness harness = new();

        ShellRun run = harness.Streamed("echo one; echo two >&2", new RecordingOutput());

        Assert.Equal(string.Empty, run.Result.Stdout);
        Assert.Equal(string.Empty, run.Result.Stderr);
        Assert.Equal(0, run.Result.ExitCode);
    }

    [Fact]
    public void ALineThatWillNotParseReportsWhyToTheSink()
    {
        using ShellHarness harness = new();
        RecordingOutput sink = new();

        ShellRun run = harness.Streamed("echo (", sink);

        Assert.NotEqual(0, run.Result.ExitCode);
        Assert.Contains(sink.Chunks, chunk => chunk.StartsWith("err:", StringComparison.Ordinal));
    }

    private sealed class RecordingOutput : IShellOutput
    {
        public List<string> Chunks { get; } = [];

        public void WriteOutput(string text) => Chunks.Add($"out:{text}");

        public void WriteError(string text) => Chunks.Add($"err:{text}");
    }
}
