using Washabi.Shared;

namespace Washabi.Server;

public sealed class GameOverviewDto
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string ThumbnailUrl { get; init; }
    public int? ReleaseYear { get; init; }
    public int? CriticScore { get; init; }
    public int? CommunityScore { get; init; }
    public string? CompletionStatus { get; init; }
    public required List<string> SourceLibraries { get; init; }
    public bool IsExample { get; init; }
}

public sealed class GameDetailDto
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string ThumbnailUrl { get; init; }
    public int? ReleaseYear { get; init; }
    public int? CriticScore { get; init; }
    public int? CommunityScore { get; init; }
    public string? DateAdded { get; init; }
    public required List<string> SourceLibraries { get; init; }
    public required List<StoreLinkDto> StoreLinks { get; init; }
    public string? CompletionStatus { get; init; }
    public required List<string> Categories { get; init; }
    public bool IsExample { get; init; }
}

public sealed class GameListResponse
{
    public required List<GameOverviewDto> Items { get; init; }
    public int Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public bool HasMore { get; init; }
    public bool IsExampleLibrary { get; init; }
}

public sealed class FacetsResponse
{
    public required List<string> Sources { get; init; }
    public required List<string> Categories { get; init; }
    public required List<string> Statuses { get; init; }
    public int? ReleaseYearMin { get; init; }
    public int? ReleaseYearMax { get; init; }
    public int? CriticScoreMin { get; init; }
    public int? CriticScoreMax { get; init; }
    public int? CommunityScoreMin { get; init; }
    public int? CommunityScoreMax { get; init; }
    public string? DateAddedMin { get; init; }
    public string? DateAddedMax { get; init; }
}
