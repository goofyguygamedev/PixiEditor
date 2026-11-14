namespace PixiEditor.Helpers;

/// <summary>
/// The states a live tool has passed through while it is still being adjusted, so an undo can step
/// back one adjustment instead of throwing the whole thing away.
/// </summary>
/// <remarks>
/// A fill, shade or outline stays open after the click so its colour, tolerance and mode can still
/// be changed. Each of those is a step the artist took and expects Ctrl+Z to walk back through.
/// Only once there is nothing left to step back to does an undo mean "drop this tool's work".
/// </remarks>
internal sealed class AdjustmentHistory<T>
{
    private readonly List<T> states = new();

    /// <summary>How many states are remembered; 1 is the tool's opening state.</summary>
    public int Count => states.Count;

    /// <summary>Whether an undo has an earlier state to return to rather than discarding.</summary>
    public bool CanStepBack => states.Count > 1;

    public void Record(T state) => states.Add(state);

    /// <summary>
    /// Records <paramref name="state"/> only if it differs from the current one.
    /// </summary>
    /// <remarks>
    /// A live tool is re-sent for reasons that are not adjustments - a fill follows the pointer
    /// while the button is held, re-sending the same settings at each pixel. Recording those would
    /// bury the artist's actual changes under a step per pixel moved, and an undo would appear to
    /// do nothing while quietly re-filling.
    /// </remarks>
    public void RecordIfChanged(T state)
    {
        if (states.Count > 0 && EqualityComparer<T>.Default.Equals(states[^1], state))
        {
            return;
        }

        states.Add(state);
    }

    /// <summary>
    /// Drops the current state and hands back the one before it.
    /// </summary>
    /// <returns>
    /// False when the opening state is all that is left: there is no adjustment to take back, so
    /// the caller should undo its change outright.
    /// </returns>
    public bool TryStepBack(out T previous)
    {
        if (!CanStepBack)
        {
            previous = default!;
            return false;
        }

        states.RemoveAt(states.Count - 1);
        previous = states[^1];
        return true;
    }
}
