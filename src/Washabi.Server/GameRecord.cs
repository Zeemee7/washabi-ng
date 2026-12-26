using Washabi.Shared;

namespace Washabi.Server;

public sealed class GameRecord
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public int? ReleaseYear { get; init; }
    public int? CriticScore { get; init; }
    public int? CommunityScore { get; init; }
    public string? DateAdded { get; init; }
    public string? CompletionStatus { get; init; }
    public string? ThumbnailVersion { get; init; }
    public string? ThumbnailContentType { get; init; }
    public List<string> SourceLibraries { get; init; } = [];
    public List<StoreLinkDto> StoreLinks { get; init; } = [];
    public List<string> Categories { get; init; } = [];
    public bool IsExample { get; init; }

    public GameMetadataDto ToMetadata()
    {
        return new GameMetadataDto
        {
            Title = Title,
            Description = Description,
            ReleaseYear = ReleaseYear,
            CriticScore = CriticScore,
            CommunityScore = CommunityScore,
            DateAdded = DateAdded,
            CompletionStatus = CompletionStatus,
            ThumbnailVersion = ThumbnailVersion,
            SourceLibraries = [.. SourceLibraries],
            StoreLinks = StoreLinks.Select(link => new StoreLinkDto { Name = link.Name, Url = link.Url }).ToList(),
            Categories = [.. Categories]
        };
    }

    public string ThumbnailUrl
    {
        get
        {
            if (IsExample)
            {
                return $"/api/games/{Uri.EscapeDataString(Id)}/thumbnail";
            }

            var version = ThumbnailVersion == null
                ? "0"
                : Convert.ToHexString(
                    System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(ThumbnailVersion)))[..10].ToLowerInvariant();
            return $"/api/games/{Uri.EscapeDataString(Id)}/thumbnail?v={version}";
        }
    }
}
