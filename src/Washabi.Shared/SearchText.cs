using System;
using System.Collections.Generic;
using System.Text;

namespace Washabi.Shared
{
    /// <summary>
    /// Normalizes titles and search terms. Only letters and digits are significant and are
    /// concatenated into a lowercase sequence. Unquoted searches ignore articles and coordinating
    /// conjunctions in the search term; quoted searches keep them. A query matches when its
    /// concatenated sequence occurs anywhere in the title's concatenated sequence.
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

        public static string Normalize(string text)
        {
            return string.Concat(Tokenize(text));
        }

        public static bool Matches(string title, string searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return true;
            }

            var queryTokens = ParseQuery(searchTerm, out _);
            if (queryTokens.Count == 0)
            {
                return true;
            }

            var query = string.Concat(queryTokens);
            var normalizedTitle = Normalize(title);
            return normalizedTitle.IndexOf(query, StringComparison.Ordinal) >= 0;
        }

        private static bool IsStopWord(string token)
        {
            return StopWords.Contains(token);
        }
    }
}
