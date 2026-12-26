using System.Globalization;
using Washabi.Shared;

namespace Washabi.Server;

public static class GamePayloadValidator
{
    public const int MaxThumbnailBytes = 20 * 1024 * 1024;
    private const int MaxThumbnailBase64Length = 28_000_000;

    private static readonly HashSet<string> AllowedThumbnailTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png", "image/jpeg", "image/webp", "image/gif"
    };

    public static bool TryNormalizeId(string? value, out string normalized)
    {
        if (Guid.TryParse(value, out var guid))
        {
            normalized = guid.ToString("D").ToLowerInvariant();
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    public static bool TryValidate(GameUpsertRequest? request, out byte[]? thumbnailBytes, out string? error)
    {
        thumbnailBytes = null;
        error = null;
        if (request == null)
        {
            error = "Request body is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 500)
        {
            error = "Title is required and must be at most 500 characters.";
            return false;
        }

        if (request.Description == null || request.Description.Length > 200_000)
        {
            error = "Description is required and must be at most 200000 characters.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.DateAdded) ||
            !DateTimeOffset.TryParse(
                request.DateAdded,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out _))
        {
            error = "A valid dateAdded value is required.";
            return false;
        }

        if (request.ReleaseYear is < 1000 or > 9999)
        {
            error = "releaseYear must be between 1000 and 9999.";
            return false;
        }

        if (request.CriticScore is < 0 or > 100)
        {
            error = "criticScore must be between 0 and 100.";
            return false;
        }

        if (request.CommunityScore is < 0 or > 100)
        {
            error = "communityScore must be between 0 and 100.";
            return false;
        }

        if (!ValidateStringList(request.SourceLibraries, "sourceLibraries", out var sourcesError))
        {
            error = sourcesError;
            return false;
        }

        if (!ValidateStringList(request.Categories, "categories", out var categoriesError))
        {
            error = categoriesError;
            return false;
        }

        if (request.CompletionStatus?.Length > 200)
        {
            error = "completionStatus must be at most 200 characters.";
            return false;
        }

        if (request.ThumbnailVersion?.Length > 1000)
        {
            error = "thumbnailVersion must be at most 1000 characters.";
            return false;
        }

        request.SourceLibraries ??= [];
        request.Categories ??= [];
        request.StoreLinks ??= [];

        if (request.StoreLinks.Count > 100)
        {
            error = "At most 100 store links are allowed.";
            return false;
        }

        foreach (var link in request.StoreLinks)
        {
            if (link == null)
            {
                error = "Store links must not be null.";
                return false;
            }

            if (link.Name?.Length > 200)
            {
                error = "Store link name must be at most 200 characters.";
                return false;
            }

            var url = link.Url?.Trim();
            if (string.IsNullOrWhiteSpace(url) || url.Length > 2000 ||
                !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                error = "Store link URLs must be absolute http or https URLs.";
                return false;
            }
        }

        if (request.Thumbnail != null)
        {
            if (string.IsNullOrWhiteSpace(request.Thumbnail.ContentType) ||
                !AllowedThumbnailTypes.Contains(request.Thumbnail.ContentType.Trim()))
            {
                error = "Thumbnail content type must be image/png, image/jpeg, image/webp, or image/gif.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(request.Thumbnail.DataBase64) ||
                request.Thumbnail.DataBase64.Length > MaxThumbnailBase64Length)
            {
                error = "Thumbnail data is missing or too large.";
                return false;
            }

            try
            {
                thumbnailBytes = Convert.FromBase64String(request.Thumbnail.DataBase64);
            }
            catch (FormatException)
            {
                error = "Thumbnail data is not valid base64.";
                return false;
            }

            if (thumbnailBytes.Length == 0 || thumbnailBytes.Length > MaxThumbnailBytes)
            {
                error = "Thumbnail must be between 1 byte and 20 MB.";
                return false;
            }

            if (!MatchesContentType(thumbnailBytes, request.Thumbnail.ContentType.Trim()))
            {
                error = "Thumbnail bytes do not match the declared content type.";
                return false;
            }
        }

        return true;
    }

    private static bool ValidateStringList(List<string>? values, string name, out string? error)
    {
        error = null;
        if (values == null)
        {
            return true;
        }

        if (values.Count > 100)
        {
            error = $"{name} must contain at most 100 values.";
            return false;
        }

        if (values.Any(value => value != null && value.Length > 200))
        {
            error = $"Entries in {name} must be at most 200 characters.";
            return false;
        }

        return true;
    }

    private static bool MatchesContentType(byte[] bytes, string contentType)
    {
        if (contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            return bytes.Length >= 8 &&
                   bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
                   bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;
        }

        if (contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        }

        if (contentType.Equals("image/gif", StringComparison.OrdinalIgnoreCase))
        {
            return bytes.Length >= 6 &&
                   bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == '8' &&
                   (bytes[4] == '7' || bytes[4] == '9') && bytes[5] == 'a';
        }

        if (contentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase))
        {
            return bytes.Length >= 12 &&
                   bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F' &&
                   bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P';
        }

        return false;
    }
}
