namespace Sharp.Shell.Execution;

public interface IShellOutput
{
    void WriteOutput(string text);

    void WriteError(string text);
}
