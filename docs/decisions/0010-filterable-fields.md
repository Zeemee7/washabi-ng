# 0010 — Filterable metadata fields

## Context

The requirements originally allowed filtering on every list metadata field except title, description and thumbnail, which implicitly included store links. The updated requirements explicitly enumerate the filter fields: release year, source library, critic score, date added, completion status and categories. Store links remain part of a game's metadata and are still displayed in the detail view.

## Options

### Keep the store links filter in addition to the required fields

- Pros: no change to existing UI or API; users could still narrow by store.
- Cons: contradicts the explicit list of filter fields; keeps a UI section, facet field, query parameter and backend matching logic that are no longer required.

### Remove the store links filter from UI, query API and facets

- Pros: matches the requirements exactly; smaller filter contract, simpler UI and less code to test and maintain; facet computation no longer touches store links.
- Cons: clients sending `link=...` no longer get filtering; only the bundled web app consumes the public read API, so no external integration is affected.

## Decision

Remove store links from the filterable fields. The filter panel only offers source library, completion status, categories, release year, critic score and date added. `FacetsResponse` no longer exposes store links, `GameQuery` ignores unknown query parameters such as `link`, and store links stay stored, synchronized and rendered in the game detail dialog.

Addendum: the later requirement update added community score as an additional filter field; see [0011](0011-community-score-and-overview-fields.md). Store links remain excluded from filters.
