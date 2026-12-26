# 0012 — Compact substring title search

## Context

The requirements changed title search semantics. Matching must be case-insensitive and consider only letters and digits, ignoring spaces and punctuation in both title and search term and concatenating the remaining characters. The query matches when its concatenated sequence occurs anywhere in the title's concatenated sequence (including inside a word). Unquoted queries drop articles and coordinating conjunctions from the search term before matching; quoted queries keep them. Query words must appear in the same order and next to each other as in the title.

## Options

### Tokenize and match contiguous token sequences with prefix matching

- Pros: stop words are handled as whole words; quoted phrases are strict word sequences.
- Cons: does not match inside words (`witch` would not match `Caravan SandWitch`), which violates the new requirement.

### Concatenate normalized letters/digits and match as substring

- Pros: satisfies matching anywhere in the title, including inside words and across punctuation/spaces (`half life 2` matches `Half-Life 2`); simple and fast.
- Cons: quoted short words can match inside unrelated words (`"the"` matches `Brothers`), which is an inherent consequence of substring matching.

## Decision

Use the shared `SearchText` implementation: tokenize into lowercase Unicode letter/digit runs. For unquoted terms, remove the stop words `a, an, the, and, or, nor, but, yet, so, for` from the query tokens; quoted terms keep all tokens. Concatenate the query tokens and the title tokens (title stop words are kept) into compact sequences and match when the query sequence occurs anywhere in the title sequence.

This makes `command and CONQUER` match `Command & Conquer`, `witch` match both `Caravan SandWitch` and `The Witcher`, `half life 2` match `Half-Life 2`, `"the witcher"` match `The Witcher`, and `"command and conquer"` not match `Command & Conquer`. An empty normalized query (for example an unquoted `the`) matches all games.
