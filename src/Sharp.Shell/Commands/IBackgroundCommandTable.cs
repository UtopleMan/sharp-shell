namespace Sharp.Shell.Commands;

// WARNING: kill must reach a process only through this table. Anything that resolves a PID here
// makes every process on the machine killable from the shell.
public interface IBackgroundCommandTable
{
    IReadOnlyList<BackgroundCommandRow> List();

    KillAnswer Kill(int number);

    KillAnswer Probe(int number);
}

public sealed record BackgroundCommandRow(
    int Number,
    string State,
    TimeSpan Elapsed,
    string Description,
    string Command,
    string LogPath);

public enum KillAnswer
{
    NoSuchCommand,
    Running,
    Finished,
}
