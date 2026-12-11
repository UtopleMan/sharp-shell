using System.Text;
using Sharp.Shell.Execution;

namespace Sharp.Shell.Commands;

// WARNING: arguments must stay ignored rather than refused. A refused flag hands `ps aux` to the
// native tier, which lists every process on the machine.
public sealed class PsApplet(IBackgroundCommandTable table) : IApplet
{
    private const int COMMAND_WIDTH = 40;

    public string Name => "ps";

    public bool Mutates => false;

    public FlagSupport CheckFlags(IReadOnlyList<string> arguments) => FlagSupport.Supported;

    public AppletRun Run(AppletContext context)
    {
        IReadOnlyList<BackgroundCommandRow> rows = table.List();

        return new AppletRun
        {
            Output = TextStream.FromText(rows.Count == 0 ? "no background commands\n" : Listing(rows)),
        };
    }

    private static string Listing(IReadOnlyList<BackgroundCommandRow> rows)
    {
        List<string[]> cells = [.. rows.Select(Cells)];
        int[] widths = [.. Enumerable.Range(0, cells[0].Length - 1).Select(column => cells.Max(row => row[column].Length))];
        StringBuilder listing = new();

        foreach (string[] row in cells)
        {
            listing.AppendJoin("  ", row.Select((cell, column) => column < widths.Length ? cell.PadRight(widths[column]) : cell));
            listing.Append('\n');
        }

        return listing.ToString();
    }

    private static string[] Cells(BackgroundCommandRow row) =>
        [$"{row.Number}", row.State, Elapsed(row.Elapsed), row.Description, Clipped(row.Command), row.LogPath];

    private static string Elapsed(TimeSpan elapsed)
    {
        if (elapsed.TotalHours >= 1)
        {
            return $"{(int)elapsed.TotalHours}h{elapsed.Minutes:00}m";
        }

        if (elapsed.TotalMinutes >= 1)
        {
            return $"{elapsed.Minutes}m{elapsed.Seconds:00}s";
        }

        return $"{elapsed.Seconds}s";
    }

    private static string Clipped(string command)
    {
        string oneLine = command.ReplaceLineEndings(" ");
        return oneLine.Length <= COMMAND_WIDTH ? oneLine : $"{oneLine[..(COMMAND_WIDTH - 1)]}…";
    }
}
