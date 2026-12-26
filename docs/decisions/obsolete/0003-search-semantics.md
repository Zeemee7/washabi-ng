# 0003 — Title search semantics

> **Obsolete:** Superseded by [0012 — Compact substring title search](../0012-compact-substring-search.md). Requirements now specify matching on concatenated letters and digits anywhere in the title, and removing stop words only from the search term.

## Context

Requirements define case-insensitive search that only considers letters and digits. Without quotes, articles and coordinating conjunctions are removed from the search term, and the example `command and CONQUER` must match `Command & Conquer`. Quoted terms keep their words.

## Options

### Normalize to tokens and match token sequences with prefix matching

- Pros: punctuation (including `&`) is ignored; stop words are handled as whole words; stop words are removed from both the title and query in unquoted mode, so `command and conquer` matches both `Command & Conquer` and `Command and Conquer`; quoted searches preserve stop words (`"the"` matches `The Witcher` but not `Brothers`); partial words still work as prefixes (`"wit"` matches `The Witcher`).
- Cons: a search inside a word (not at its start, e.g. `quer`) does not match.

### Compact alphanumeric substring matching

- Pros: very simple; partial-word matches anywhere inside a word.
- Cons: false positives for quoted short words (`"the"` would match `Brothers`); removing stop words from the query while keeping them in the title can prevent an otherwise natural match (`command conquer` vs `Command and Conquer`).

## Decision

Use the shared `SearchText` implementation: tokenize into lowercase Unicode letter/digit runs, ignore all other characters, and match query tokens as a contiguous sequence against title tokens using prefix comparison per token. For unquoted terms, remove the stop words `a, an, the, and, or, nor, but, yet, so, for` from both the query and title tokens. For terms wrapped in double quotes, keep stop words on both sides and require an exact token phrase (with prefix matching on the final word boundary).

An empty normalized query (for example an unquoted `the`) matches all games.
