namespace Sharp.Shell.Commands;

// What ps and kill can see: the commands the host moved to the background for this session, and
// nothing else. kill reaches a process only through this table, so no PID on the machine is
// addressable from the shell.
public interface IBackgroundCommandTable
{
    IReadOnlyList<BackgroundCommandRow> List();

    // Stops the command and every process tree under it when it is running; answers what it was.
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
