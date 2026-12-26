using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Washabi.Shared;

namespace Washabi.Plugin.Core
{
    public sealed class ThumbnailPayload
    {
        public byte[] Bytes { get; set; }
        public string ContentType { get; set; }
    }

    public sealed class LocalGame
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public int? ReleaseYear { get; set; }
        public List<string> SourceLibraries { get; set; } = new List<string>();
        public int? CriticScore { get; set; }
        public int? CommunityScore { get; set; }
        public DateTimeOffset? DateAdded { get; set; }
        public List<StoreLinkDto> StoreLinks { get; set; } = new List<StoreLinkDto>();
        public string CompletionStatus { get; set; }
        public List<string> Categories { get; set; } = new List<string>();
        public bool IsHidden { get; set; }
        public string ThumbnailVersion { get; set; }
        public Func<CancellationToken, Task<ThumbnailPayload>> ThumbnailLoader { get; set; }
    }

    /// <summary>
    /// A DuplicateHider group, ordered by DuplicateHider priority. The first visible game is the
    /// representative; all source libraries in the group are combined.
    /// </summary>
    public sealed class LocalGameGroup
    {
        public List<LocalGame> Games { get; set; } = new List<LocalGame>();
    }

    public sealed class ResolvedGame
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public int? ReleaseYear { get; set; }
        public List<string> SourceLibraries { get; set; } = new List<string>();
        public int? CriticScore { get; set; }
        public int? CommunityScore { get; set; }
        public DateTimeOffset? DateAdded { get; set; }
        public List<StoreLinkDto> StoreLinks { get; set; } = new List<StoreLinkDto>();
        public string CompletionStatus { get; set; }
        public List<string> Categories { get; set; } = new List<string>();
        public string ThumbnailVersion { get; set; }
        public Func<CancellationToken, Task<ThumbnailPayload>> ThumbnailLoader { get; set; }
    }

    public static class LibraryResolver
    {
        public static List<ResolvedGame> Resolve(IEnumerable<LocalGameGroup> groups)
        {
            var resolved = new List<ResolvedGame>();
            if (groups == null)
            {
                return resolved;
            }

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in groups)
            {
                if (group?.Games == null || group.Games.Count == 0)
                {
                    continue;
                }

                var games = group.Games.Where(game => game != null).ToList();
                var representative = games.FirstOrDefault(game => !game.IsHidden);
                if (representative == null)
                {
                    continue;
                }

                var id = representative.Id;
                if (string.IsNullOrWhiteSpace(id) || !seenIds.Add(id))
                {
                    continue;
                }

                var sources = games
                    .SelectMany(game => game.SourceLibraries ?? new List<string>())
                    .Where(source => !string.IsNullOrWhiteSpace(source))
                    .Select(source => source.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(source => source, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(source => source, StringComparer.Ordinal)
                    .ToList();

                resolved.Add(new ResolvedGame
                {
                    Id = id,
                    Title = representative.Title ?? string.Empty,
                    Description = representative.Description ?? string.Empty,
                    ReleaseYear = representative.ReleaseYear,
                    SourceLibraries = sources,
                    CriticScore = representative.CriticScore,
                    CommunityScore = representative.CommunityScore,
                    DateAdded = representative.DateAdded,
                    StoreLinks = representative.StoreLinks ?? new List<StoreLinkDto>(),
                    CompletionStatus = representative.CompletionStatus,
                    Categories = representative.Categories ?? new List<string>(),
                    ThumbnailVersion = representative.ThumbnailVersion,
                    ThumbnailLoader = representative.ThumbnailLoader
                });
            }

            return resolved;
        }
    }
}
