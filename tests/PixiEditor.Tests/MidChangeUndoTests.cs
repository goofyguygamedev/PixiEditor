using System.Reflection;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors;
using PixiEditor.Models.DocumentModels.UpdateableChangeExecutors.Features;

namespace PixiEditor.Tests;

/// <summary>
/// Guards the pairing that made undo do nothing over a still-open tool.
/// </summary>
/// <remarks>
/// A tool that stays open after the click reports whether it has an adjustment to step back
/// through. When it has not, the keypress falls through to the editor's own undo - and that
/// refuses outright while a blocking change is active. So any executor offering mid-change undo
/// has to stop blocking once the button is up, or the artist gets no undo at all.
/// </remarks>
public class MidChangeUndoTests
{
    [Fact]
    public void EveryToolOfferingMidChangeUndoStopsBlockingWhenReleased()
    {
        List<string> blocking = new();

        foreach (Type executor in MidChangeUndoableExecutors())
        {
            PropertyInfo? property = executor.GetProperty(
                nameof(UpdateableChangeExecutor.BlocksOtherActions),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (property?.GetMethod?.DeclaringType == typeof(UpdateableChangeExecutor))
            {
                blocking.Add(executor.Name);
            }
        }

        Assert.Empty(blocking);
    }

    [Fact]
    public void ThereAreToolsToCheck()
    {
        // Guards the guard: a reflection sweep that silently matches nothing proves nothing.
        Assert.NotEmpty(MidChangeUndoableExecutors());
    }

    private static List<Type> MidChangeUndoableExecutors() =>
        typeof(UpdateableChangeExecutor).Assembly.GetTypes()
            .Where(type => !type.IsAbstract
                           && typeof(UpdateableChangeExecutor).IsAssignableFrom(type)
                           && typeof(IMidChangeUndoableExecutor).IsAssignableFrom(type))
            .ToList();
}
