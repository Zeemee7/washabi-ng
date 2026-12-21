# 0005 — DuplicateHider integration

## Context

Playnite libraries can contain the same game from multiple stores. DuplicateHider is a required extension that hides duplicate copies based on a user-defined source priority. Washabi must contain each game only once and list all source libraries of its copies. Hidden games that are not part of an active duplicate group must be removed from Washabi.

## Options

### Reference DuplicateHider at compile time

- Pros: direct API calls.
- Cons: DuplicateHider is distributed as a Playnite extension, not a stable NuGet package; a compile-time reference could break on versions or force shipping DuplicateHider binaries.

### Resolve duplicate groups by title ourselves

- Pros: no dependency.
- Cons: ignores DuplicateHider's configured priorities, filters, ignored games and custom groups; duplicates would differ from what the user sees in Playnite.

### Use DuplicateHider's runtime instance via reflection

- Pros: uses DuplicateHider's actual grouping and priority decisions; no extra package dependency; compatible across DuplicateHider versions exposing the public `GetCopies(Game)` method.
- Cons: if DuplicateHider is not installed or changes that method name, Washabi Sync cannot group duplicates and shows a bell notification instead of syncing.

## Decision

The plugin looks up `DuplicateHider.DuplicateHiderPlugin` in loaded Playnite assemblies, gets its public static `Instance`, and invokes its public `GetCopies(Game)` method via reflection.

For each DuplicateHider group:

- the first non-hidden game in DuplicateHider's priority order is the representative synced to Washabi;
- source libraries of all games in the group (including hidden duplicates) are unioned and sorted;
- if all games in the group are hidden, the group is omitted from Washabi.

Startup synchronization is scheduled after a delay and retries while Playnite's `GameAdditionAllowed` flag is false during library updates; `OnLibraryUpdated` triggers a debounced sync after Playnite finishes updating libraries and metadata.
