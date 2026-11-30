using System.Reflection;
using Avalonia.Input;
using PixiEditor.Helpers;
using PixiEditor.Models.Commands.Attributes.Commands;
using PixiEditor.ViewModels.Dock;
using PixiEditor.ViewModels.SubViewModels;
using Xunit;

namespace PixiEditor.Tests;

public class ArrowKeyNudgeTests
{
    [Fact]
    public void ALiveTransformTakesTheArrowKeys()
    {
        Assert.True(ArrowKeyNudge.ShouldMoveObject(true, false, false));
    }

    [Fact]
    public void TheMoveToolTakesThemWithSomethingChosen()
    {
        // Its box is down until something is moved, so the tool and a chosen layer are enough.
        Assert.True(ArrowKeyNudge.ShouldMoveObject(false, true, true));
    }

    [Fact]
    public void TheMoveToolWithNothingChosenLeavesThemAlone()
    {
        Assert.False(ArrowKeyNudge.ShouldMoveObject(false, true, false));
    }

    [Fact]
    public void AnotherToolLeavesThemToTheTimeline()
    {
        Assert.False(ArrowKeyNudge.ShouldMoveObject(false, false, true));
    }

    /// <summary>
    /// Choosing the layer to move puts the keyboard in the Layers panel, so a nudge restricted to
    /// the viewport is dead exactly when it is wanted.
    /// </summary>
    [Fact]
    public void NudgeShortcutsReachTheLayersPanel()
    {
        MethodInfo[] nudgeMethods = typeof(SelectionViewModel)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.Name.StartsWith("NudgeSelectedObject"))
            .ToArray();

        Assert.NotEmpty(nudgeMethods);

        List<Command.BasicAttribute> commands = nudgeMethods
            .SelectMany(method => method.GetCustomAttributes<Command.BasicAttribute>())
            .ToList();

        // Four directions, each plain and with Shift.
        Assert.Equal(8, commands.Count);

        foreach (Command.BasicAttribute command in commands)
        {
            Assert.NotNull(command.ShortcutContexts);
            Assert.Contains(typeof(LayersDockViewModel), command.ShortcutContexts!);
            Assert.Contains(typeof(ViewportWindowViewModel), command.ShortcutContexts!);
        }
    }

    /// <summary>
    /// The fault this guards. Alt and a drag move the selected pixels in every layer, but Alt and
    /// an arrow key did nothing whatsoever: the nudges were bound to the arrows alone and to
    /// Shift+arrow, a shortcut matches its modifiers exactly, and nothing claimed Alt+arrow.
    /// </summary>
    [Fact]
    public void AltAndAnArrowKeyMovesEveryLayer()
    {
        List<Command.BasicAttribute> commands = typeof(SelectionViewModel)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.Name.StartsWith("NudgeAllLayers"))
            .SelectMany(method => method.GetCustomAttributes<Command.BasicAttribute>())
            .ToList();

        // Four directions, each with Alt and with Alt+Shift for the step.
        Assert.Equal(8, commands.Count);

        Key[] arrows = [Key.Left, Key.Right, Key.Up, Key.Down];

        foreach (Key arrow in arrows)
        {
            Assert.Contains(commands,
                command => command.Key == arrow && command.Modifiers == KeyModifiers.Alt);
            Assert.Contains(commands,
                command => command.Key == arrow &&
                           command.Modifiers == (KeyModifiers.Alt | KeyModifiers.Shift));
        }

        foreach (Command.BasicAttribute command in commands)
        {
            Assert.NotNull(command.ShortcutContexts);
            Assert.Contains(typeof(LayersDockViewModel), command.ShortcutContexts!);
            Assert.Contains(typeof(ViewportWindowViewModel), command.ShortcutContexts!);
        }
    }
}
