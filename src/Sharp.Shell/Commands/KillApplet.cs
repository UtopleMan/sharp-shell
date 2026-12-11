using Sharp.Shell.Execution;

namespace Sharp.Shell.Commands;

// WARNING: every flag must stay accepted. A refused flag hands the line to the native tier, where
// kill reaches every process on the machine rather than this session's background commands.
public sealed class KillApplet(IBackgroundCommandTable table) : IApplet
{
    private const string PROBE = "-0";

    public string Name => "kill";

    public bool Mutates => true;

    public bool MutatesWith(IReadOnlyList<string> arguments) => !IsProbe(arguments);

    public FlagSupport CheckFlags(IReadOnlyList<string> arguments) => FlagSupport.Supported;

    public AppletRun Run(AppletContext context)
    {
        IReadOnlyList<string> operands = FlagReader.Operands(context.Arguments, "-s", "-n");

        if (operands.Count == 0 || context.Arguments.Contains("-l"))
        {
            context.WriteError("kill: usage: kill [-0] N... (N is a background command number from ps)\n");
            return AppletRun.Failed(2);
        }

        Func<string, List<string>, Action<string>, bool> answer = IsProbe(context.Arguments) ? Probe : Kill;
        List<string> output = [];
        int failures = operands.Count(operand => !answer(operand, output, context.WriteError));

        return new AppletRun { Output = output, ExitCode = failures == 0 ? 0 : 1 };
    }

    private bool Kill(string operand, List<string> output, Action<string> writeError)
    {
        switch (AnswerFor(operand, table.Kill))
        {
            case KillAnswer.Running:
                output.Add($"background command {operand} killed\n");
                return true;
            case KillAnswer.Finished:
                writeError($"kill: background command {operand} has finished\n");
                return false;
            default:
                writeError($"kill: no background command {operand}\n");
                return false;
        }
    }

    private bool Probe(string operand, List<string> output, Action<string> writeError)
    {
        switch (AnswerFor(operand, table.Probe))
        {
            case KillAnswer.Running:
                output.Add($"background command {operand} is running\n");
                return true;
            case KillAnswer.Finished:
                output.Add($"background command {operand} is not running\n");
                return false;
            default:
                writeError($"kill: no background command {operand}\n");
                return false;
        }
    }

    private static KillAnswer AnswerFor(string operand, Func<int, KillAnswer> ask)
    {
        if (NumberOf(operand) is not { } number)
        {
            return KillAnswer.NoSuchCommand;
        }

        return ask(number);
    }

    private static int? NumberOf(string operand)
    {
        string digits = operand.StartsWith('%') ? operand[1..] : operand;
        return digits.Length > 0 && digits.All(char.IsAsciiDigit) && int.TryParse(digits, out int number) ? number : null;
    }

    private static bool IsProbe(IReadOnlyList<string> arguments) => arguments.Contains(PROBE);
}
