using System;
using System.Collections.Generic;
using System.Text;

namespace Washabi.Shared
{
    /// <summary>
    /// Normalizes titles and search terms. Only letters and digits are significant.
    /// Unquoted searches ignore articles and coordinating conjunctions; quoted searches keep them.
    /// </summary>
    public static class SearchText
    {
        private static readonly HashSet<string> StopWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "a", "an", "the", "and", "or", "nor", "but", "yet", "so", "for"
        };

        public static List<string> Tokenize(string text)
        {
            var tokens = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return tokens;
            }

            var current = new StringBuilder();
            foreach (var character in text)
            {
                if (char.IsLetterOrDigit(character))
                {
                    current.Append(char.ToLowerInvariant(character));
                }
                else if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
            }

            if (current.Length > 0)
            {
                tokens.Add(current.ToString());
            }

            return tokens;
        }

        public static bool IsQuoted(string term)
        {
            if (term == null)
            {
                return false;
            }

            var trimmed = term.Trim();
            return trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"';
        }

        public static List<string> ParseQuery(string term, out bool quoted)
        {
            quoted = IsQuoted(term);
            var trimmed = term == null ? string.Empty : term.Trim();
            if (quoted)
            {
                trimmed = trimmed.Substring(1, trimmed.Length - 2);
            }

            var tokens = Tokenize(trimmed);
            if (!quoted)
            {
                tokens.RemoveAll(IsStopWord);
            }

            return tokens;
        }

        public static bool Matches(string title, string searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return true;
            }

            var queryTokens = ParseQuery(searchTerm, out var quoted);
            if (queryTokens.Count == 0)
            {
                return true;
            }

            var titleTokens = Tokenize(title);
            if (!quoted)
            {
                titleTokens.RemoveAll(IsStopWord);
            }

            if (queryTokens.Count > titleTokens.Count)
            {
                return false;
            }

            for (var start = 0; start <= titleTokens.Count - queryTokens.Count; start++)
            {
                var matches = true;
                for (var offset = 0; offset < queryTokens.Count; offset++)
                {
                    var titleToken = titleTokens[start + offset];
                    var queryToken = queryTokens[offset];
                    if (!titleToken.StartsWith(queryToken, StringComparison.Ordinal))
                    {
                        matches = false;
                        break;
                    }
                }

                if (matches)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsStopWord(string token)
        {
            return StopWords.Contains(token);
        }
    }
}
