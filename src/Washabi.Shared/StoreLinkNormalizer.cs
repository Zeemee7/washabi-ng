using System;

namespace Washabi.Shared
{
    public static class StoreLinkNormalizer
    {
        /// <summary>
        /// Normalizes a store link from Playnite. Invalid or non-http(s) URLs are rejected so they
        /// cannot break sync or become unsafe links in the web UI. Scheme-less web URLs such as
        /// "www.example.com/game" are upgraded to https.
        /// </summary>
        public static bool TryNormalize(string name, string url, out StoreLinkDto link)
        {
            link = null;
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }

            var trimmed = url.Trim();
            if (trimmed.Length > 2000)
            {
                return false;
            }

            if (!TryCreateHttpUri(trimmed))
            {
                if (trimmed.IndexOf("://", StringComparison.Ordinal) >= 0 || HasScheme(trimmed))
                {
                    return false;
                }

                var schemeEnd = trimmed.IndexOf('/');
                var authority = schemeEnd >= 0 ? trimmed.Substring(0, schemeEnd) : trimmed;
                if (!authority.Contains("."))
                {
                    return false;
                }

                trimmed = "https://" + trimmed;
                if (!TryCreateHttpUri(trimmed))
                {
                    return false;
                }
            }

            link = new StoreLinkDto
            {
                Name = (name ?? string.Empty).Trim(),
                Url = trimmed
            };
            if (link.Name.Length > 200)
            {
                link.Name = link.Name.Substring(0, 200);
            }

            return true;
        }

        private static bool TryCreateHttpUri(string value)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        private static bool HasScheme(string value)
        {
            var colon = value.IndexOf(':');
            if (colon <= 0)
            {
                return false;
            }

            for (var index = 0; index < colon; index++)
            {
                var character = value[index];
                if (index == 0)
                {
                    if (!char.IsLetter(character))
                    {
                        return false;
                    }
                }
                else if (!char.IsLetterOrDigit(character) && character != '+' && character != '-' && character != '.')
                {
                    return false;
                }
            }

            return true;
        }
    }
}
