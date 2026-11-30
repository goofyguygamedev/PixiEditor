namespace PixiEditor.Helpers;

/// <summary>One row of the History panel.</summary>
/// <param name="Steps">Negative undoes, positive redoes; zero is where the document stands now.</param>
internal readonly record struct HistoryRow(string Label, bool IsCurrent, bool IsUndone, int Steps);

/// <summary>
/// Lays out the History panel's rows: what has been done, oldest first, then what has been undone
/// and can still be redone.
/// </summary>
internal static class HistoryRows
{
    public static List<HistoryRow> Build(IReadOnlyList<string> undo, bool undoTruncated, IReadOnlyList<string> redo)
    {
        List<HistoryRow> rows = new(undo.Count + redo.Count + 1);

        // "Start" is only offered when the whole history is on show. Past the cap the oldest steps
        // are not listed, so there is no start to jump back to.
        if (!undoTruncated)
        {
            rows.Add(new HistoryRow("Start", undo.Count == 0, false, -undo.Count));
        }

        for (int i = 0; i < undo.Count; i++)
        {
            int stepsBack = undo.Count - 1 - i;
            rows.Add(new HistoryRow(undo[i], stepsBack == 0, false, -stepsBack));
        }

        for (int i = 0; i < redo.Count; i++)
        {
            rows.Add(new HistoryRow(redo[i], false, true, i + 1));
        }

        return rows;
    }
}
