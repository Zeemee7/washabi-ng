using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using Washabi.Plugin.Core;
using Washabi.Shared;

namespace Washabi.Plugin
{
    public sealed class WashabiSyncPlugin : GenericPlugin
    {
        public static readonly Guid PluginId = Guid.Parse("e4f0c3f2-9a61-4c0e-8f1e-3d8b2c6a7f10");

        private const string ConfigNotificationId = "washabi-sync-config";
        private const string DuplicateHiderNotificationId = "washabi-sync-duplicatehider";
        private const string AuthNotificationId = "washabi-sync-auth";
        private const string IncompatibleNotificationId = "washabi-sync-incompatible";
        private const string ErrorNotificationId = "washabi-sync-error";

        private static readonly ILogger logger = LogManager.GetLogger();
        private static readonly TimeSpan StartupSyncDelay = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan LibraryUpdatedSyncDelay = TimeSpan.FromSeconds(1.5);
        private static readonly TimeSpan SyncRetryDelay = TimeSpan.FromSeconds(2);

        private readonly WashabiSyncSettings settings;
        private readonly object syncGate = new object();
        private readonly CancellationTokenSource lifetimeCts = new CancellationTokenSource();
        private readonly HttpClient coverHttpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        private CancellationTokenSource syncCts;
        private Task syncTask = Task.CompletedTask;
        private object duplicateHiderInstance;
        private Delegate duplicateHiderGroupUpdatedHandler;

        public override Guid Id => PluginId;

        public WashabiSyncPlugin(IPlayniteAPI api) : base(api)
        {
            try
            {
                settings = LoadPluginSettings<WashabiSyncSettings>() ?? new WashabiSyncSettings();
            }
            catch (Exception exception)
            {
                logger.Error(exception, "Washabi Sync could not load its settings; using defaults.");
                settings = new WashabiSyncSettings();
            }

            settings.Attach(this);
            Properties = new GenericPluginProperties { HasSettings = true };
        }

        public override ISettings GetSettings(bool firstRunSettings)
        {
            return settings;
        }

        public override UserControl GetSettingsView(bool firstRunSettings)
        {
            return new WashabiSyncSettingsView();
        }

        internal void OnSettingsSaved()
        {
            logger.Info("Washabi Sync settings were saved.");
            if (settings.IsConfigured())
            {
                ClearNotification(ConfigNotificationId);
                ScheduleSync(SyncRetryDelay);
            }
            else
            {
                Notify(
                    ConfigNotificationId,
                    "Washabi Sync is not configured. Open the plugin settings to enter the server URL and API key.",
                    NotificationType.Error,
                    OpenSettings);
            }
        }

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            logger.Info("Washabi Sync started; scheduling synchronization.");
            TrySubscribeDuplicateHider();
            ScheduleSync(StartupSyncDelay);
        }

        public override void OnLibraryUpdated(OnLibraryUpdatedEventArgs args)
        {
            logger.Info("Playnite library update finished; scheduling Washabi synchronization.");
            ScheduleSync(LibraryUpdatedSyncDelay);
        }

        public override void OnApplicationStopped(OnApplicationStoppedEventArgs args)
        {
            logger.Info("Washabi Sync stopping.");
            CancelPendingWork();
        }

        public override void Dispose()
        {
            CancelPendingWork();
            coverHttpClient.Dispose();
            base.Dispose();
        }

        private void CancelPendingWork()
        {
            try
            {
                lifetimeCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed.
            }

            lock (syncGate)
            {
                try
                {
                    syncCts?.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed.
                }
            }

            UnsubscribeDuplicateHider();
        }

        private void TrySubscribeDuplicateHider()
        {
            try
            {
                var type = DuplicateHiderBridge.FindPluginType();
                var instance = DuplicateHiderBridge.GetInstance(type);
                if (type == null || instance == null)
                {
                    return;
                }

                var eventInfo = type.GetEvent("GroupUpdated", BindingFlags.Public | BindingFlags.Instance);
                if (eventInfo == null ||
                    !eventInfo.EventHandlerType.IsAssignableFrom(typeof(EventHandler<IEnumerable<Guid>>)))
                {
                    return;
                }

                var handler = new EventHandler<IEnumerable<Guid>>(OnDuplicateHiderGroupUpdated);
                eventInfo.AddEventHandler(instance, handler);
                duplicateHiderInstance = instance;
                duplicateHiderGroupUpdatedHandler = handler;
                logger.Debug("Washabi Sync subscribed to DuplicateHider group updates.");
            }
            catch (Exception exception)
            {
                logger.Debug(exception, "Washabi Sync could not subscribe to DuplicateHider group updates.");
            }
        }

        private void UnsubscribeDuplicateHider()
        {
            if (duplicateHiderInstance == null || duplicateHiderGroupUpdatedHandler == null)
            {
                return;
            }

            try
            {
                var eventInfo = duplicateHiderInstance.GetType()
                    .GetEvent("GroupUpdated", BindingFlags.Public | BindingFlags.Instance);
                eventInfo?.RemoveEventHandler(duplicateHiderInstance, duplicateHiderGroupUpdatedHandler);
            }
            catch (Exception exception)
            {
                logger.Debug(exception, "Washabi Sync could not unsubscribe from DuplicateHider group updates.");
            }
            finally
            {
                duplicateHiderInstance = null;
                duplicateHiderGroupUpdatedHandler = null;
            }
        }

        private void OnDuplicateHiderGroupUpdated(object sender, IEnumerable<Guid> updatedIds)
        {
            logger.Debug("DuplicateHider groups changed; scheduling Washabi synchronization.");
            ScheduleSync(LibraryUpdatedSyncDelay);
        }

        private void ScheduleSync(TimeSpan delay)
        {
            lock (syncGate)
            {
                if (lifetimeCts.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    syncCts?.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed.
                }

                var localCts = CancellationTokenSource.CreateLinkedTokenSource(lifetimeCts.Token);
                syncCts = localCts;
                var token = localCts.Token;
                var previous = syncTask ?? Task.CompletedTask;
                syncTask = Task.Run(async () =>
                {
                    try
                    {
                        await previous.ConfigureAwait(false);
                    }
                    catch
                    {
                        // Previous sync handled its own errors.
                    }

                    try
                    {
                        await Task.Delay(delay, token).ConfigureAwait(false);
                        while (!token.IsCancellationRequested && IsPlayniteLibraryUpdateRunning())
                        {
                            await Task.Delay(1500, token).ConfigureAwait(false);
                        }

                        if (!token.IsCancellationRequested)
                        {
                            await RunSyncAsync(token).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        logger.Info("Washabi Sync was cancelled.");
                    }
                    catch (Exception exception)
                    {
                        logger.Error(exception, "Washabi Sync failed unexpectedly.");
                        Notify(ErrorNotificationId, "Washabi Sync failed: " + exception.Message, NotificationType.Error);
                    }
                });
            }
        }

        private bool IsPlayniteLibraryUpdateRunning()
        {
            try
            {
                return PlayniteApi.MainView.UIDispatcher.Invoke(() =>
                {
                    var model = System.Windows.Application.Current?.MainWindow?.DataContext;
                    if (model == null)
                    {
                        return false;
                    }

                    var property = model.GetType().GetProperty("GameAdditionAllowed");
                    if (property == null || property.PropertyType != typeof(bool))
                    {
                        return false;
                    }

                    return !(bool)property.GetValue(model);
                });
            }
            catch (Exception exception)
            {
                logger.Debug(exception, "Washabi Sync could not check Playnite's library update state.");
                return false;
            }
        }

        private async Task RunSyncAsync(CancellationToken cancellationToken)
        {
            if (!settings.IsConfigured())
            {
                Notify(
                    ConfigNotificationId,
                    "Washabi Sync is not configured. Open the plugin settings to enter the server URL and API key.",
                    NotificationType.Error,
                    OpenSettings);
                return;
            }

            var duplicateHiderType = DuplicateHiderBridge.FindPluginType();
            if (duplicateHiderType == null)
            {
                logger.Warn("DuplicateHider extension was not found; Washabi sync skipped.");
                Notify(
                    DuplicateHiderNotificationId,
                    "Washabi Sync requires the DuplicateHider extension. Install and enable DuplicateHider, then restart Playnite.",
                    NotificationType.Error);
                return;
            }

            List<LocalGameGroup> groups;
            try
            {
                groups = PlayniteApi.MainView.UIDispatcher.Invoke(() => BuildLibrarySnapshot(duplicateHiderType));
            }
            catch (Exception exception)
            {
                logger.Error(exception, "Washabi Sync could not read the Playnite library.");
                Notify(ErrorNotificationId, "Washabi Sync could not read the Playnite library.", NotificationType.Error);
                return;
            }

            if (groups == null)
            {
                logger.Warn("DuplicateHider instance is not available yet; Washabi sync skipped.");
                Notify(
                    DuplicateHiderNotificationId,
                    "DuplicateHider is still loading. Washabi Sync will retry when Playnite finishes loading or updates its library.",
                    NotificationType.Info);
                return;
            }

            var progress = new StatusBarProgress(PlayniteApi.MainView.UIDispatcher, logger);
            try
            {
                using (var api = new HttpWashabiSyncApi(settings.ServerUrl, settings.ApiKey))
                {
                    var engine = new WashabiSyncEngine(api);
                    var result = await engine.SyncAsync(groups, progress, cancellationToken).ConfigureAwait(false);
                    logger.Info(
                        $"Washabi Sync finished: {result.Uploaded} uploaded, {result.Unchanged} unchanged, {result.Removed} removed.");
                    ClearNotification(ConfigNotificationId);
                    ClearNotification(DuplicateHiderNotificationId);
                    ClearNotification(AuthNotificationId);
                    ClearNotification(IncompatibleNotificationId);
                    ClearNotification(ErrorNotificationId);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.Info("Washabi Sync was cancelled; already transferred games remain stored.");
                throw;
            }
            catch (OperationCanceledException exception)
            {
                logger.Error(exception, "Washabi Sync timed out.");
                Notify(ErrorNotificationId, "Washabi Sync timed out while contacting the Washabi server.", NotificationType.Error);
            }
            catch (WashabiAuthenticationException exception)
            {
                logger.Error(exception, "Washabi Sync authentication failed.");
                Notify(
                    AuthNotificationId,
                    "Washabi Sync: the server rejected the API key. Check the plugin settings.",
                    NotificationType.Error,
                    OpenSettings);
            }
            catch (WashabiIncompatibleException exception)
            {
                logger.Error(exception, "Washabi Sync protocol is incompatible with the server.");
                Notify(
                    IncompatibleNotificationId,
                    "Washabi Sync is not compatible with the Washabi server. Update the plugin or server. " +
                    (string.IsNullOrWhiteSpace(exception.ServerVersion)
                        ? string.Empty
                        : "Server version: " + exception.ServerVersion + "."),
                    NotificationType.Error);
            }
            catch (WashabiSyncException exception)
            {
                logger.Error(exception, "Washabi synchronization failed.");
                Notify(ErrorNotificationId, "Washabi Sync failed: " + exception.Message, NotificationType.Error);
            }
            catch (HttpRequestException exception)
            {
                logger.Error(exception, "Washabi server could not be reached.");
                Notify(
                    ErrorNotificationId,
                    "Washabi Sync could not reach the Washabi server: " + exception.Message,
                    NotificationType.Error);
            }
            catch (Exception exception)
            {
                logger.Error(exception, "Washabi synchronization failed unexpectedly.");
                Notify(ErrorNotificationId, "Washabi Sync failed: " + exception.Message, NotificationType.Error);
            }
            finally
            {
                progress.Hide();
            }
        }

        private List<LocalGameGroup> BuildLibrarySnapshot(Type duplicateHiderType)
        {
            var duplicateHider = DuplicateHiderBridge.GetInstance(duplicateHiderType);
            if (duplicateHider == null)
            {
                return null;
            }

            var allGames = PlayniteApi.Database.Games.ToList();
            var visited = new HashSet<Guid>();
            var groups = new List<LocalGameGroup>(allGames.Count);

            foreach (var game in allGames)
            {
                if (game == null || !visited.Add(game.Id))
                {
                    continue;
                }

                var copies = DuplicateHiderBridge.GetCopies(duplicateHider, game)
                    .Where(copy => copy != null)
                    .ToList();
                if (copies.Count == 0)
                {
                    copies.Add(game);
                }

                foreach (var copy in copies)
                {
                    visited.Add(copy.Id);
                }

                var group = new LocalGameGroup();
                foreach (var copy in copies)
                {
                    group.Games.Add(CreateLocalGame(copy));
                }

                groups.Add(group);
            }

            return groups;
        }

        private LocalGame CreateLocalGame(Game game)
        {
            var local = new LocalGame
            {
                Id = game.Id.ToString("D").ToLowerInvariant(),
                Title = game.Name ?? string.Empty,
                Description = game.Description ?? string.Empty,
                ReleaseYear = game.ReleaseYear.HasValue && game.ReleaseYear.Value > 0 ? game.ReleaseYear : null,
                SourceLibraries = new List<string> { GetSourceName(game) },
                CriticScore = game.CriticScore,
                DateAdded = GetDateAdded(game),
                StoreLinks = GetStoreLinks(game),
                CompletionStatus = GetCompletionStatusName(game),
                Categories = GetCategoryNames(game),
                IsHidden = game.Hidden
            };
            ConfigureThumbnail(game, local);
            return local;
        }

        private string GetSourceName(Game game)
        {
            if (game.SourceId == Guid.Empty)
            {
                return "Playnite";
            }

            var source = PlayniteApi.Database.Sources.Get(game.SourceId);
            return string.IsNullOrWhiteSpace(source?.Name) ? "Playnite" : source.Name;
        }

        private string GetCompletionStatusName(Game game)
        {
            if (game.CompletionStatusId == Guid.Empty)
            {
                return null;
            }

            var status = PlayniteApi.Database.CompletionStatuses.Get(game.CompletionStatusId);
            return string.IsNullOrWhiteSpace(status?.Name) ? null : status.Name;
        }

        private List<string> GetCategoryNames(Game game)
        {
            var names = new List<string>();
            if (game.CategoryIds == null)
            {
                return names;
            }

            foreach (var categoryId in game.CategoryIds)
            {
                var category = PlayniteApi.Database.Categories.Get(categoryId);
                if (category != null && !string.IsNullOrWhiteSpace(category.Name))
                {
                    names.Add(category.Name);
                }
            }

            return names;
        }

        private static DateTimeOffset? GetDateAdded(Game game)
        {
            if (!game.Added.HasValue)
            {
                // Keep the required metadata complete and deterministic for unusual games without Added.
                return new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
            }

            var added = game.Added.Value;
            if (added.Kind == DateTimeKind.Unspecified)
            {
                added = DateTime.SpecifyKind(added, DateTimeKind.Local);
            }

            return new DateTimeOffset(added).ToUniversalTime();
        }

        private List<StoreLinkDto> GetStoreLinks(Game game)
        {
            var links = new List<StoreLinkDto>();
            if (game.Links == null)
            {
                return links;
            }

            foreach (var link in game.Links)
            {
                if (link == null)
                {
                    continue;
                }

                if (StoreLinkNormalizer.TryNormalize(link.Name, link.Url, out var normalized))
                {
                    links.Add(normalized);
                }
                else if (!string.IsNullOrWhiteSpace(link.Url))
                {
                    logger.Debug($"Washabi Sync skipped invalid store link '{link.Url}' for game '{game.Name}'.");
                }
            }

            return links;
        }

        private void ConfigureThumbnail(Game game, LocalGame local)
        {
            var cover = game.CoverImage;
            if (string.IsNullOrWhiteSpace(cover))
            {
                return;
            }

            if (Uri.TryCreate(cover, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                local.ThumbnailVersion = "url:" + cover;
                local.ThumbnailLoader = token => DownloadCoverAsync(uri, token);
                return;
            }

            string fullPath;
            try
            {
                fullPath = PlayniteApi.Database.GetFullFilePath(cover);
            }
            catch (Exception exception)
            {
                logger.Debug(exception, $"Washabi Sync could not resolve cover path '{cover}'.");
                return;
            }

            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
            {
                return;
            }

            var contentType = DetectContentType(fullPath);
            if (contentType == null)
            {
                return;
            }

            try
            {
                var info = new FileInfo(fullPath);
                local.ThumbnailVersion = string.Format(
                    CultureInfo.InvariantCulture,
                    "file:{0}:{1}:{2}",
                    cover,
                    info.Length,
                    info.LastWriteTimeUtc.Ticks);
                local.ThumbnailLoader = token =>
                {
                    try
                    {
                        if (!File.Exists(fullPath))
                        {
                            return Task.FromResult<ThumbnailPayload>(null);
                        }

                        return Task.FromResult(new ThumbnailPayload
                        {
                            Bytes = File.ReadAllBytes(fullPath),
                            ContentType = contentType
                        });
                    }
                    catch (Exception exception)
                    {
                        logger.Debug(exception, $"Washabi Sync could not read cover '{fullPath}'.");
                        return Task.FromResult<ThumbnailPayload>(null);
                    }
                };
            }
            catch (Exception exception)
            {
                logger.Debug(exception, $"Washabi Sync could not inspect cover '{fullPath}'.");
            }
        }

        private async Task<ThumbnailPayload> DownloadCoverAsync(Uri uri, CancellationToken cancellationToken)
        {
            try
            {
                using (var response = await coverHttpClient
                           .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                           .ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        return null;
                    }

                    if (response.Content.Headers.ContentLength > 5 * 1024 * 1024)
                    {
                        return null;
                    }

                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var memory = new MemoryStream())
                    {
                        var buffer = new byte[8192];
                        int read;
                        while ((read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                        {
                            memory.Write(buffer, 0, read);
                            if (memory.Length > 5 * 1024 * 1024)
                            {
                                return null;
                            }
                        }

                        var bytes = memory.ToArray();
                        var contentType = DetectContentType(bytes);
                        if (contentType == null)
                        {
                            return null;
                        }

                        return new ThumbnailPayload { Bytes = bytes, ContentType = contentType };
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.Warn(exception, $"Washabi Sync could not download cover '{uri}'.");
                return null;
            }
        }

        private static string DetectContentType(string path)
        {
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    var buffer = new byte[16];
                    var read = stream.Read(buffer, 0, buffer.Length);
                    if (read < 12)
                    {
                        return null;
                    }

                    return DetectContentType(buffer);
                }
            }
            catch
            {
                return null;
            }
        }

        private static string DetectContentType(byte[] bytes)
        {
            if (bytes.Length >= 8 &&
                bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
                bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
            {
                return "image/png";
            }

            if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            {
                return "image/jpeg";
            }

            if (bytes.Length >= 6 &&
                bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == '8' &&
                (bytes[4] == '7' || bytes[4] == '9') && bytes[5] == 'a')
            {
                return "image/gif";
            }

            if (bytes.Length >= 12 &&
                bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F' &&
                bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P')
            {
                return "image/webp";
            }

            return null;
        }

        private void Notify(string id, string text, NotificationType type, Action action = null)
        {
            try
            {
                PlayniteApi.Notifications.Remove(id);
                PlayniteApi.Notifications.Add(action == null
                    ? new NotificationMessage(id, text, type)
                    : new NotificationMessage(id, text, type, action));
            }
            catch (Exception exception)
            {
                logger.Warn(exception, "Washabi Sync could not add a Playnite notification.");
            }
        }

        private void ClearNotification(string id)
        {
            try
            {
                PlayniteApi.Notifications.Remove(id);
            }
            catch
            {
                // Ignore notification cleanup failures.
            }
        }

        private void OpenSettings()
        {
            try
            {
                OpenSettingsView();
            }
            catch (Exception exception)
            {
                logger.Warn(exception, "Washabi Sync could not open its settings view.");
            }
        }
    }
}
