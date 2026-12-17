namespace PixiEditor.Extensions.CommonApi.UserPreferences.Settings.PixiEditor;

public static class PixiEditorSettings
{
    private const string PixiEditor = "PixiEditor";

    public static class Palettes
    {
        public static LocalSetting<IEnumerable<string>> FavouritePalettes { get; } =
            LocalSetting.NonOwned<IEnumerable<string>>(PixiEditor);

        /// <summary>
        /// The folder the palette import and export dialogs last used. Kept apart from anything
        /// to do with images: with no start location of our own, the picker opens wherever the
        /// application last was, which is usually where an image was saved.
        /// </summary>
        public static LocalSetting<string> LastPaletteDirectory { get; } =
            LocalSetting.NonOwned<string>(PixiEditor);
    }

    public static class Update
    {
        public static SyncedSetting<bool> CheckUpdatesOnStartup { get; } = SyncedSetting.NonOwned(PixiEditor, true);

        public static SyncedSetting<string> UpdateChannel { get; } = SyncedSetting.NonOwned<string>(PixiEditor);
    }

    public static class Debug
    {
        public static SyncedSetting<bool> IsDebugModeEnabled { get; } = SyncedSetting.NonOwned<bool>(PixiEditor);

        public static LocalSetting<string> PoEditorApiKey { get; } = new($"{PixiEditor}:POEditor_API_Key");
    }

    public static class Tools
    {
        public static SyncedSetting<bool> EnableSharedToolbar { get; } = SyncedSetting.NonOwned<bool>(PixiEditor);

        public static SyncedSetting<bool> SelectionTintingEnabled { get; } = SyncedSetting.NonOwned(PixiEditor, true);

        public static SyncedSetting<RightClickMode> RightClickMode { get; } =
            SyncedSetting.NonOwned<RightClickMode>(PixiEditor);

        public static SyncedSetting<bool> IsPenModeEnabled { get; } = SyncedSetting.NonOwned<bool>(PixiEditor);

        public static SyncedSetting<string> PrimaryToolset { get; } =
            SyncedSetting.NonOwned<string>(PixiEditor, "PAINT_TOOLSET");

        public static SyncedSetting<bool> AutoRasterizeNestedLayersOnDraw { get; } = SyncedSetting.NonOwned<bool>(PixiEditor);
    }

    public static class File
    {
        public static SyncedSetting<int> DefaultNewFileWidth { get; } = SyncedSetting.NonOwned(PixiEditor, 64);

        public static SyncedSetting<int> DefaultNewFileHeight { get; } = SyncedSetting.NonOwned(PixiEditor, 64);

        public static LocalSetting<IEnumerable<string>> RecentlyOpened { get; } =
            LocalSetting.NonOwned<IEnumerable<string>>(PixiEditor, []);

        public static SyncedSetting<int> MaxOpenedRecently { get; } =
            SyncedSetting.NonOwned(PixiEditor, PreferencesConstants.MaxOpenedRecentlyDefault);
    }

    public static class StartupWindow
    {
        public static SyncedSetting<bool> ShowStartupWindow { get; } = SyncedSetting.NonOwned(PixiEditor, true);

        public static SyncedSetting<bool> DisableNewsPanel { get; } = SyncedSetting.NonOwned<bool>(PixiEditor);

        public static SyncedSetting<bool> NewsPanelCollapsed { get; } = SyncedSetting.NonOwned<bool>(PixiEditor);

        public static SyncedSetting<IEnumerable<int>> LastCheckedNewsIds { get; } =
            SyncedSetting.NonOwned<IEnumerable<int>>(PixiEditor);
    }

    public static class Discord
    {
        public static SyncedSetting<bool> EnableRichPresence { get; } = SyncedSetting.NonOwned(PixiEditor, true);

        public static SyncedSetting<bool> ShowDocumentName { get; } = SyncedSetting.NonOwned<bool>(PixiEditor);

        public static SyncedSetting<bool> ShowDocumentSize { get; } = SyncedSetting.NonOwned(PixiEditor, true);

        public static SyncedSetting<bool> ShowLayerCount { get; } = SyncedSetting.NonOwned(PixiEditor, true);
    }

    public static class Analytics
    {
        public static SyncedSetting<bool> AnalyticsEnabled { get; } = SyncedSetting.NonOwned(PixiEditor, true);
    }

    public static class Scene
    {
        public static SyncedSetting<bool> AutoScaleBackground { get; } = SyncedSetting.NonOwned(PixiEditor,
            PreferencesConstants.AutoScaleBackgroundDefault, PreferencesConstants.AutoScaleBackground);

        public static SyncedSetting<double> CustomBackgroundScaleX { get; } = SyncedSetting.NonOwned(PixiEditor,
            PreferencesConstants.CustomBackgroundScaleDefault, PreferencesConstants.CustomBackgroundScaleX);

        public static SyncedSetting<double> CustomBackgroundScaleY { get; } = SyncedSetting.NonOwned(PixiEditor,
            PreferencesConstants.CustomBackgroundScaleDefault, PreferencesConstants.CustomBackgroundScaleY);

        public static SyncedSetting<string> PrimaryBackgroundColor { get; } = SyncedSetting.NonOwned(PixiEditor,
            PreferencesConstants.PrimaryBackgroundColorDefault, PreferencesConstants.PrimaryBackgroundColor);

        public static SyncedSetting<string> SecondaryBackgroundColor { get; } = SyncedSetting.NonOwned(PixiEditor,
            PreferencesConstants.SecondaryBackgroundColorDefault, PreferencesConstants.SecondaryBackgroundColor);
    }

    public static class Performance
    {
        public static SyncedSetting<int> MaxBilinearSampleSize { get; } = SyncedSetting.NonOwned(
            PixiEditor,
            PreferencesConstants.MaxBilinearSampleSizeDefault,
            PreferencesConstants.MaxBilinearSampleSize);

        public static SyncedSetting<bool> DisablePreviews { get; } = SyncedSetting.NonOwned(
            PixiEditor,
            PreferencesConstants.DisablePreviewsDefault,
            PreferencesConstants.DisablePreviews);
    }

    public static class Accessibility
    {
        public static SyncedSetting<double> UiScaleFactor { get; } = SyncedSetting.NonOwned(PixiEditor,
            1d, PreferencesConstants.UiScaleFactor);
    }
    
    public static class Appearance
    {
        public static SyncedSetting<bool> UseSystemDecorations { get; } = SyncedSetting.NonOwned(
            PixiEditor,
            PreferencesConstants.UseSystemWindowDecorationsDefault,
            PreferencesConstants.UseSystemWindowDecorations);
    }
    
    public static class Extensions
    {
        public static SyncedSetting<IEnumerable<string>> DisabledExtensions { get; } =
            SyncedSetting.NonOwned<IEnumerable<string>>(PixiEditor, []);
        
        public static SyncedSetting<string> DisplayedCurrency { get; } =
            SyncedSetting.NonOwned<string>(PixiEditor, null);

        public static LocalSetting<DateTime> LastFetchedAvailableExtensionsDate { get; } =
            LocalSetting.NonOwned<DateTime>(PixiEditor, DateTime.MinValue);

        public static LocalSetting<DateTime> LastFetchedExtensionsLayoutDate { get; } =
            LocalSetting.NonOwned<DateTime>(PixiEditor, DateTime.MinValue);

        public static LocalSetting<DateTime> LastFetchedExchangeRateDate { get; } =
            LocalSetting.NonOwned<DateTime>(PixiEditor, DateTime.MinValue);

        public static LocalSetting<double> LastFetchedExchangeRate { get; } =
            LocalSetting.NonOwned<double>(PixiEditor, 0);
    }

    public static class Timelapse
    {
        public static SyncedSetting<bool> Enabled { get; } = SyncedSetting.NonOwned(PixiEditor, true);

        public static SyncedSetting<TimelapseCaptureTrigger> CaptureTrigger { get; } =
            SyncedSetting.NonOwned(PixiEditor, TimelapseCaptureTrigger.OnActionComplete);

        public static SyncedSetting<TimelapseCaptureSource> CaptureSource { get; } =
            SyncedSetting.NonOwned(PixiEditor, TimelapseCaptureSource.ArtworkOnly);

        public static SyncedSetting<TimelapseBackground> Background { get; } =
            SyncedSetting.NonOwned(PixiEditor, TimelapseBackground.White);

        /// <summary>Gap between frames while a stroke is in progress, in seconds.</summary>
        public static SyncedSetting<double> DrawingIntervalSeconds { get; } =
            SyncedSetting.NonOwned(PixiEditor, 0.25);

        /// <summary>
        /// How many completed actions one captured frame stands for. One captures every action,
        /// which is the original behaviour; higher values thin the recording out so the capture
        /// is not paid on every stroke, fill and layer change.
        /// </summary>
        public static SyncedSetting<int> CaptureEveryNthAction { get; } =
            SyncedSetting.NonOwned(PixiEditor, 1);

        /// <summary>
        /// How often the recorder checks for a change it could not capture the moment an action
        /// finished. A safety net, not the capture rate.
        /// </summary>
        public static SyncedSetting<double> SweepIntervalSeconds { get; } =
            SyncedSetting.NonOwned(PixiEditor, 2d);

        /// <summary>Roughly how long an exported replay should run.</summary>
        public static SyncedSetting<double> TargetDurationSeconds { get; } =
            SyncedSetting.NonOwned(PixiEditor, 30d);

        /// <summary>
        /// How long a replay holds on its last frame, in seconds, so it does not cut away from the
        /// finished picture the moment the last stroke lands.
        /// </summary>
        public static SyncedSetting<double> LastFrameDurationSeconds { get; } =
            SyncedSetting.NonOwned(PixiEditor, 1d);

        /// <summary>
        /// How many pixels a second this machine got through the last time it rendered a replay,
        /// which is what the export window's estimate is built on. Zero until one has been
        /// rendered, and local rather than synced because it is a fact about the machine rather
        /// than a preference.
        /// </summary>
        public static LocalSetting<double> RenderPixelsPerSecond { get; } =
            LocalSetting.NonOwned<double>(PixiEditor);

        /// <summary>
        /// Ends the replay on the artwork by itself, even when the recording is of the whole
        /// window. The clip finishes on the picture rather than on a shot of the editor.
        /// </summary>
        public static SyncedSetting<bool> ArtOnlyLastFrame { get; } =
            SyncedSetting.NonOwned(PixiEditor, true);

        /// <summary>Remembered gap between sprites in a generated atlas.</summary>
        public static SyncedSetting<int> SpriteAtlasSpacing { get; } = SyncedSetting.NonOwned(PixiEditor, 2);
    }
}
