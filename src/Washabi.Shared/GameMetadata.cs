using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Washabi.Shared
{
    public static class GameMetadataNormalizer
    {
        public static GameMetadataDto Normalize(GameMetadataDto source)
        {
            if (source == null)
            {
                return new GameMetadataDto();
            }

            var normalized = new GameMetadataDto
            {
                Title = source.Title ?? string.Empty,
                Description = source.Description ?? string.Empty,
                ReleaseYear = source.ReleaseYear,
                CriticScore = source.CriticScore,
                CommunityScore = source.CommunityScore,
                DateAdded = NormalizeDate(source.DateAdded),
                CompletionStatus = string.IsNullOrWhiteSpace(source.CompletionStatus)
                    ? null
                    : source.CompletionStatus.Trim(),
                SourceLibraries = NormalizeStrings(source.SourceLibraries),
                Categories = NormalizeStrings(source.Categories),
                StoreLinks = NormalizeLinks(source.StoreLinks),
                ThumbnailVersion = string.IsNullOrWhiteSpace(source.ThumbnailVersion)
                    ? null
                    : source.ThumbnailVersion
            };

            return normalized;
        }

        public static string NormalizeDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            if (DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                return parsed.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);
            }

            return value.Trim();
        }

        private static List<string> NormalizeStrings(List<string> values)
        {
            if (values == null)
            {
                return new List<string>();
            }

            return values
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToList();
        }

        private static List<StoreLinkDto> NormalizeLinks(List<StoreLinkDto> links)
        {
            if (links == null)
            {
                return new List<StoreLinkDto>();
            }

            return links
                .Where(link => link != null && !string.IsNullOrWhiteSpace(link.Url))
                .Select(link => new StoreLinkDto
                {
                    Name = string.IsNullOrWhiteSpace(link.Name) ? string.Empty : link.Name.Trim(),
                    Url = link.Url.Trim()
                })
                .Distinct()
                .OrderBy(link => link.Name, StringComparer.Ordinal)
                .ThenBy(link => link.Url, StringComparer.Ordinal)
                .ToList();
        }
    }

    public static class GameFingerprint
    {
        public static string Compute(GameMetadataDto metadata)
        {
            var normalized = GameMetadataNormalizer.Normalize(metadata);
            var builder = new StringBuilder();

            Append(builder, "title", normalized.Title);
            Append(builder, "description", normalized.Description);
            Append(builder, "releaseYear", normalized.ReleaseYear?.ToString(CultureInfo.InvariantCulture));
            AppendList(builder, "sources", normalized.SourceLibraries);
            Append(builder, "criticScore", normalized.CriticScore?.ToString(CultureInfo.InvariantCulture));
            Append(builder, "communityScore", normalized.CommunityScore?.ToString(CultureInfo.InvariantCulture));
            Append(builder, "dateAdded", normalized.DateAdded);
            Append(builder, "completionStatus", normalized.CompletionStatus);
            AppendList(builder, "categories", normalized.Categories);
            Append(builder, "storeLinks.count", normalized.StoreLinks.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var link in normalized.StoreLinks)
            {
                Append(builder, "storeLink.name", link.Name);
                Append(builder, "storeLink.url", link.Url);
            }

            Append(builder, "thumbnailVersion", normalized.ThumbnailVersion);

            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()));
                var result = new StringBuilder(hash.Length * 2);
                foreach (var value in hash)
                {
                    result.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                }

                return result.ToString();
            }
        }

        private static void AppendList(StringBuilder builder, string name, List<string> values)
        {
            Append(builder, name + ".count", (values?.Count ?? 0).ToString(CultureInfo.InvariantCulture));
            if (values == null)
            {
                return;
            }

            foreach (var value in values)
            {
                Append(builder, name, value);
            }
        }

        private static void Append(StringBuilder builder, string name, string value)
        {
            builder.Append(name).Append('=');
            if (value == null)
            {
                builder.Append("-1:");
            }
            else
            {
                builder.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
            }

            builder.Append('\n');
        }
    }
}
