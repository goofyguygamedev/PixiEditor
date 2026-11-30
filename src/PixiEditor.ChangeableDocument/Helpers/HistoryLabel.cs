using System.Collections.Concurrent;
using System.Text;

namespace PixiEditor.ChangeableDocument.Helpers;

/// <summary>
/// Turns a change's type into the name the History panel shows for it.
/// </summary>
public static class HistoryLabel
{
    private static readonly ConcurrentDictionary<Type, string> cache = new();

    /// <summary>
    /// A change's class name, split up: DrawRasterLine_UpdateableChange reads "Draw Raster Line".
    /// </summary>
    /// <remarks>
    /// Cached by type. The panel is refreshed after every stroke, and a name is fixed for the life
    /// of the process, so building it again each time is work for nothing.
    /// </remarks>
    public static string Describe(Type changeType) =>
        cache.GetOrAdd(changeType, static type => Split(type.Name));

    /// <summary>Splits a change's class name into words.</summary>
    public static string Split(string typeName)
    {
        string name = typeName.Split('_')[0];
        StringBuilder label = new(name.Length + 4);

        foreach (char character in name)
        {
            if (char.IsUpper(character) && label.Length > 0)
            {
                label.Append(' ');
            }

            label.Append(character);
        }

        return label.ToString();
    }
}
