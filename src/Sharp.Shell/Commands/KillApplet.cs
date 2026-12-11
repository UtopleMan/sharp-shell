using Sharp.Shell.Execution;

namespace Sharp.Shell.Commands;

// kill N stops background command N and every process tree under it; kill -0 N asks whether it
// runs. Operands are background command numbers (or %N), never PIDs. Every invocation is owned:
// a signal flag is accepted and means "stop", because a refused flag would hand the line to the
// native tier, where kill reaches every process on the machine.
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

        bool isProbe = IsProbe(context.Arguments);
        List<string> output = [];
        int failures = operands.Count(operand => !Answer(operand, isProbe, output, context.WriteError));

        return new AppletRun { Output = output, ExitCode = failures == 0 ? 0 : 1 };
    }

    private bool Answer(string operand, bool isProbe, List<string> output, Action<string> writeError)
    {
        KillAnswer answer = NumberOf(operand) is { } number
            ? isProbe ? table.Probe(number) : table.Kill(number)
            : KillAnswer.NoSuchCommand;

        switch (answer)
        {
            case KillAnswer.NoSuchCommand:
                writeError($"kill: no background command {operand}\n");
                return false;
            case KillAnswer.Running when isProbe:
                output.Add($"background command {operand} is running\n");
                return true;
            case KillAnswer.Running:
                output.Add($"background command {operand} killed\n");
                return true;
            case KillAnswer.Finished when isProbe:
                output.Add($"background command {operand} is not running\n");
                return false;
            default:
                writeError($"kill: background command {operand} has finished\n");
                return false;
        }
    }

    private static int? NumberOf(string operand)
    {
        string digits = operand.StartsWith('%') ? operand[1..] : operand;
        return digits.Length > 0 && digits.All(char.IsAsciiDigit) && int.TryParse(digits, out int number) ? number : null;
    }

    private static bool IsProbe(IReadOnlyList<string> arguments) => arguments.Contains(PROBE);
}
