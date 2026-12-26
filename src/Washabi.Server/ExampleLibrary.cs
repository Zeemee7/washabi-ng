using System.Reflection;
using Washabi.Shared;

namespace Washabi.Server;

public sealed class ExampleLibrary
{
    public IReadOnlyList<GameRecord> Games { get; }
    private readonly Dictionary<string, (string FileName, string ContentType)> _thumbnails;

    public ExampleLibrary()
    {
        _thumbnails = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["example-doom"] = ("doom.svg", "image/svg+xml"),
            ["example-dune-2"] = ("dune2.svg", "image/svg+xml"),
            ["example-goblins-3"] = ("goblins3.svg", "image/svg+xml")
        };

        Games =
        [
            new GameRecord
            {
                Id = "example-doom",
                Title = "Doom",
                Description = "<p>Fight your way through a demon-infested Mars base in the genre-defining first-person shooter.</p><p>This is an example game shown until your Playnite library is synchronized.</p>",
                ReleaseYear = 1993,
                CriticScore = 87,
                CommunityScore = 92,
                DateAdded = "2026-03-15T12:00:00.0000000Z",
                CompletionStatus = "Played",
                SourceLibraries = ["GOG", "Steam"],
                Categories = ["Action", "First-Person Shooter"],
                StoreLinks =
                [
                    new StoreLinkDto { Name = "Steam", Url = "https://store.steampowered.com/app/2280/DOOM/" },
                    new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/doom" }
                ],
                ThumbnailVersion = "example-doom-v1",
                IsExample = true
            },
            new GameRecord
            {
                Id = "example-dune-2",
                Title = "Dune 2",
                Description = "<p>Command the Houses of Atreides, Harkonnen, or Ordos on the desert planet Arrakis in the classic real-time strategy game.</p><p>This is an example game shown until your Playnite library is synchronized.</p>",
                ReleaseYear = 1992,
                CriticScore = 92,
                CommunityScore = 94,
                DateAdded = "2026-02-10T12:00:00.0000000Z",
                CompletionStatus = "Beaten",
                SourceLibraries = ["GOG"],
                Categories = ["Real-Time Strategy", "Strategy"],
                StoreLinks =
                [
                    new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/dune_ii" }
                ],
                ThumbnailVersion = "example-dune-2-v1",
                IsExample = true
            },
            new GameRecord
            {
                Id = "example-goblins-3",
                Title = "Goblins 3",
                Description = "<p>Guide Blount through a humorous point-and-click adventure with clever puzzles and hand-drawn scenes.</p><p>This is an example game shown until your Playnite library is synchronized.</p>",
                ReleaseYear = 1993,
                CriticScore = 84,
                CommunityScore = 89,
                DateAdded = "2026-01-20T12:00:00.0000000Z",
                CompletionStatus = "Plan to Play",
                SourceLibraries = ["GOG"],
                Categories = ["Adventure", "Point & Click"],
                StoreLinks =
                [
                    new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/goblins_quest_3" }
                ],
                ThumbnailVersion = "example-goblins-3-v1",
                IsExample = true
            }
        ];
    }

    public GameRecord? Find(string id)
    {
        return Games.FirstOrDefault(game => string.Equals(game.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public (Stream Stream, string ContentType)? OpenThumbnail(string id)
    {
        if (!_thumbnails.TryGetValue(id, out var thumbnail))
        {
            return null;
        }

        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"Washabi.Server.Examples.{thumbnail.FileName}";
        var stream = assembly.GetManifestResourceStream(resourceName);
        return stream == null ? null : (stream, thumbnail.ContentType);
    }
}
