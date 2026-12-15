namespace PixiEditor.Models.DocumentModels.Autosave;

internal enum AutosaveHistoryType
{
    Periodic,
    OnClose,
    Crash,

    /// <summary>
    /// The user closed this document's tab while the editor kept running. Unlike <see cref="OnClose"/>,
    /// which is written while shutting down, it says neither "the session ended cleanly" nor "reopen
    /// this next time".
    /// </summary>
    UserClosed
}
