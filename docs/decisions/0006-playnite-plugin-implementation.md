# 0006 — Playnite plugin implementation

## Context

Requirements mandate a Playnite plugin (not a script) named "Washabi Sync", authored by Simon Erhardt, using the project logo, configured in Playnite's standard settings UI, logging like other plugins, reporting attention-worthy issues via the bell notifications only (no dialogs/popups), and showing progress in Playnite's status bar.

## Options

### Generic plugin targeting .NET Framework 4.6.2 with WPF settings view

- Pros: the supported plugin type for startup/library events in Playnite; Playnite itself targets .NET Framework 4.6.2; WPF settings views are the standard extension settings mechanism; Playnite SDK provides logging (`LogManager`), notifications (`IPlayniteAPI.Notifications`) and settings persistence (`LoadPluginSettings` / `SavePluginSettings`).
- Cons: Windows-only runtime (buildable on Linux via reference assemblies); no public SDK API for status bar progress.

### PowerShell script extension

- Pros: simpler packaging.
- Cons: explicitly forbidden by requirements; limited API and UI capabilities.

## Decision

Implement `WashabiSyncPlugin` as a `GenericPlugin` in `src/Washabi.Plugin` (assembly `WashabiSync.dll`, extension id `washabi-playnite-plugin`). Synchronization logic, HTTP transport, fingerprinting and grouping resolution live in `Washabi.Plugin.Core` (multi-targeted `netstandard2.0;net462`) so they are unit-testable without Playnite or WPF.

- **Settings**: `WashabiSyncSettings` implements `ISettings` with Server URL and API key, persisted via the standard Playnite plugin settings file. The WPF settings view has a "Test connection" button that reports protocol/auth status inline; no dialogs are opened.
- **Notifications**: missing configuration, missing DuplicateHider, authentication errors, incompatible protocol versions, network failures and unexpected errors are added with stable notification ids under the bell icon. Notifications are cleared after a successful sync. No `Dialogs.ShowMessage`/popup calls are used.
- **Logging**: messages use `Playnite.SDK.LogManager.GetLogger()`, which writes to Playnite's normal log.
- **Progress**: Playnite's status bar is bound to `ProgressStatus`, `ProgressValue`, `ProgressTotal`, `ProgressActive` on the main view model, but the SDK exposes no setter. `StatusBarProgress` updates those properties through reflection on the UI dispatcher and hides the progress bar afterwards. Text follows `Synced {done}/{total} games to Washabi`.
- **Compatibility**: the API client sends the protocol version header and validates the server's response/protocol; HTTP 426 maps to a dedicated incompatible exception and bell notification.
- **Thumbnails**: local Playnite cover files are fingerprinted by path, size and UTC write ticks and read only for games that actually need uploading; HTTP cover URLs are downloaded on demand. Covers larger than 4 MB are downscaled to at most 600×900 and re-encoded as JPEG before upload. A missing cover in Washabi makes the manifest hash null so it is retried on the next sync.
