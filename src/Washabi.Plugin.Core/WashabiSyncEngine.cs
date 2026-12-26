using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Washabi.Shared;

namespace Washabi.Plugin.Core
{
    public sealed class WashabiSyncEngine
    {
        private readonly IWashabiSyncApi _api;

        public WashabiSyncEngine(IWashabiSyncApi api)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
        }

        public async Task<SyncResult> SyncAsync(
            IEnumerable<LocalGameGroup> groups,
            ISyncProgress progress,
            CancellationToken cancellationToken)
        {
            var localGames = LibraryResolver.Resolve(groups);
            var localById = new Dictionary<string, ResolvedGame>(StringComparer.OrdinalIgnoreCase);
            foreach (var game in localGames)
            {
                localById[game.Id] = game;
            }

            progress?.Update(new SyncProgressState
            {
                Text = "Checking Washabi library...",
                Indeterminate = true
            });

            var manifest = await _api.GetManifestAsync(cancellationToken).ConfigureAwait(false);
            if (manifest.ProtocolVersion != WashabiProtocol.Version)
            {
                throw new WashabiIncompatibleException(
                    "The Playnite plugin and the Washabi server use incompatible sync protocols.",
                    manifest.ProtocolVersion,
                    manifest.ServerVersion);
            }

            var serverHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (manifest.Games != null)
            {
                foreach (var entry in manifest.Games)
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.Id))
                    {
                        serverHashes[entry.Id] = entry.Hash;
                    }
                }
            }

            var uploadPlan = new List<UploadItem>();
            var unchanged = 0;
            foreach (var game in localGames)
            {
                var hash = GameFingerprint.Compute(ToMetadata(game));
                serverHashes.TryGetValue(game.Id, out var serverHash);
                if (string.IsNullOrWhiteSpace(serverHash) ||
                    !string.Equals(serverHash, hash, StringComparison.Ordinal))
                {
                    uploadPlan.Add(new UploadItem { Game = game, Hash = hash });
                }
                else
                {
                    unchanged++;
                }
            }

            var removedIds = serverHashes.Keys
                .Where(id => !localById.ContainsKey(id))
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            var total = uploadPlan.Count;
            var completed = 0;
            progress?.Update(new SyncProgressState
            {
                Text = FormatSyncedProgress(completed, total),
                Value = completed,
                Total = total
            });

            var result = new SyncResult();
            foreach (var item in uploadPlan)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var game = item.Game;
                ThumbnailPayload thumbnail = null;
                if (!string.IsNullOrWhiteSpace(game.ThumbnailVersion) && game.ThumbnailLoader != null)
                {
                    thumbnail = await game.ThumbnailLoader(cancellationToken).ConfigureAwait(false);
                }

                var request = BuildUpsertRequest(game, thumbnail);
                await _api.UploadGameAsync(game.Id, request, cancellationToken).ConfigureAwait(false);
                completed++;
                result.Uploaded++;
                result.UploadedIds.Add(game.Id);
                progress?.Update(new SyncProgressState
                {
                    Text = FormatSyncedProgress(completed, total),
                    Value = completed,
                    Total = total
                });
            }

            cancellationToken.ThrowIfCancellationRequested();
            await _api.CompleteSyncAsync(
                new CompleteSyncRequest { RemovedIds = removedIds },
                cancellationToken).ConfigureAwait(false);

            result.Unchanged = unchanged;
            result.Removed = removedIds.Count;
            return result;
        }

        public static string FormatSyncedProgress(int completed, int total)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Synced {0}/{1} games to Washabi",
                completed,
                total);
        }

        private sealed class UploadItem
        {
            public ResolvedGame Game { get; set; }
            public string Hash { get; set; }
        }

        private static GameMetadataDto ToMetadata(ResolvedGame game)
        {
            return new GameMetadataDto
            {
                Title = game.Title,
                Description = game.Description,
                ReleaseYear = game.ReleaseYear,
                SourceLibraries = game.SourceLibraries,
                CriticScore = game.CriticScore,
                CommunityScore = game.CommunityScore,
                DateAdded = game.DateAdded?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture),
                StoreLinks = game.StoreLinks,
                CompletionStatus = game.CompletionStatus,
                Categories = game.Categories,
                ThumbnailVersion = game.ThumbnailVersion
            };
        }

        private static GameUpsertRequest BuildUpsertRequest(ResolvedGame game, ThumbnailPayload thumbnail)
        {
            var metadata = GameMetadataNormalizer.Normalize(ToMetadata(game));
            var request = new GameUpsertRequest
            {
                Title = metadata.Title,
                Description = metadata.Description,
                ReleaseYear = metadata.ReleaseYear,
                SourceLibraries = metadata.SourceLibraries,
                CriticScore = metadata.CriticScore,
                CommunityScore = metadata.CommunityScore,
                DateAdded = metadata.DateAdded,
                StoreLinks = metadata.StoreLinks,
                CompletionStatus = metadata.CompletionStatus,
                Categories = metadata.Categories,
                ThumbnailVersion = metadata.ThumbnailVersion
            };

            if (thumbnail != null && thumbnail.Bytes != null && thumbnail.Bytes.Length > 0 &&
                !string.IsNullOrWhiteSpace(thumbnail.ContentType))
            {
                request.Thumbnail = new ThumbnailDto
                {
                    ContentType = thumbnail.ContentType,
                    DataBase64 = Convert.ToBase64String(thumbnail.Bytes)
                };
            }

            return request;
        }
    }
}
