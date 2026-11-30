using System.Windows.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PixiEditor.Helpers;

namespace PixiEditor.ViewModels.Document;

/// <summary>One step in a document's undo history, as listed in the History panel.</summary>
/// <remarks>
/// A row is pointed at a different step rather than replaced, because the panel is refreshed after
/// every stroke and rebuilding the collection made it discard and recreate every button each time.
/// Plain <see cref="ObservableObject"/> on purpose: a row is not a command target, and going
/// through PixiObservableObject would re-evaluate every command in the editor per row per stroke.
/// </remarks>
internal class HistoryEntryViewModel : ObservableObject
{
    private string label = string.Empty;
    private FontWeight weight = FontWeight.Normal;
    private double dim = 1;
    private int steps;

    public string Label
    {
        get => label;
        private set => SetProperty(ref label, value);
    }

    public FontWeight Weight
    {
        get => weight;
        private set => SetProperty(ref weight, value);
    }

    /// <summary>Steps that have been undone are dimmed: they are still there, but not applied.</summary>
    public double Dim
    {
        get => dim;
        private set => SetProperty(ref dim, value);
    }

    public ICommand JumpCommand { get; }

    public HistoryEntryViewModel(HistoryRow row, Action<int> jump)
    {
        // Reads the current step when clicked, so the one command survives the row being reused.
        JumpCommand = new RelayCommand(() => jump(steps));
        Update(row);
    }

    /// <summary>Points this row at another step without replacing it.</summary>
    public void Update(HistoryRow row)
    {
        Label = row.Label;
        Weight = row.IsCurrent ? FontWeight.Bold : FontWeight.Normal;
        Dim = row.IsUndone ? 0.45 : 1;
        steps = row.Steps;
    }
}
