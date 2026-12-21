# 0002 — Web frontend stack

## Context

The game library requires a modern, consistent dark UI with neon highlights, fast search/filter/sort over up to 5000 games, a detail dialog, responsive layouts showing roughly 30 games at 1920x1080 and roughly 4 on a smartphone, and testability through unit and end-to-end tests.

## Options

### React + TypeScript + Vite with hand-written CSS

- Pros: mature ecosystem, strong typing for API contracts, easy component testing with Vitest and end-to-end testing with Playwright; Vite builds static assets that the ASP.NET Core server can host directly; CSS custom properties give a bespoke design language without a heavy UI framework; DOMPurify reliably sanitizes Playnite HTML descriptions.
- Cons: adds a Node.js toolchain to frontend development and the Docker build.

### Server-rendered Razor/Blazor

- Pros: single language/runtime, less frontend infrastructure.
- Cons: richer interactions (filter drawer, incremental loading, native dialog, live search) are less fluid and harder to test across viewports; Playnite-style dynamic library UI benefits from a client-side component model.

### Plain HTML/JavaScript

- Pros: no build step.
- Cons: state management and DOM updates for filters, pagination and detail views become error-prone; no TypeScript type checking.

## Decision

Use React 19 + TypeScript + Vite, built into `src/Washabi.Server/wwwroot` and served as a static single-page app by the server. Use hand-written CSS with CSS custom properties for the dark neon design system, DOMPurify for description HTML, Vitest + Testing Library for unit tests, and Playwright for end-to-end tests.

The UI fetches server-filtered and server-sorted pages (`pageSize` 60) and loads further pages incrementally, which keeps the DOM and network payload small even with 5000 games.
