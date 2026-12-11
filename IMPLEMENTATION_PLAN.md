# implementation plan

Build in this order. Each phase should be working and tested (per `CLAUDE.md`)
before moving to the next — don't start Phase 3 with Phase 1 half-tested.
This is a minimal PoC: hit each phase's goal, don't add anything beyond it
without checking in first.

## Phase 0 — scaffolding

- Solution split: `Adversaria.Core` (no Avalonia reference) and `Adversaria.App`
  (Avalonia UI, depends on `Core`).
- `.slnx` solution file. `global.json` pinning the .NET 10 SDK (required for
  xUnit v3 under Microsoft Testing Platform v2).
- `<Nullable>enable</Nullable>` solution-wide. `TreatWarningsAsErrors` on
  `Adversaria.Core` only.
- Test projects wired up: xUnit v3, NSubstitute, `Avalonia.Headless.XUnit` for the
  App project. One trivial passing test in each, so the harness itself is proven
  before it matters.
- CSharpier config committed.

No features yet. Done when: solution builds, both test projects run green.

## Phase 1 — persistence core

The highest-risk part of the whole app — a bug here can silently corrupt the
whole library, a bug anywhere else just shows wrong text on screen. Build and test
this *before* any UI touches it; it should be fully validatable against fixtures
alone.

- Implement the `.adversaria` format exactly as `FORMAT.md` specifies:
  `manifest.json`, `library.json`, `state.json`, `covers/<book-id>.webp`.
- Atomic write: temp file on the same volume, then `File.Move(..., overwrite:
  true)`. Never write the real file directly.
- Session snapshot: one copy taken at open, kept untouched through the session,
  rotated (keep last 3–5), deleted only on clean shutdown.
- Zip entry compression: `NoCompression` for cover images, `Optimal` for the JSON
  entries.

Integration tests to write here specifically: round-trip read/write preserves
data exactly; a simulated crash mid-write never leaves a corrupt real file behind;
reopening after an unclean shutdown surfaces the rotated snapshot correctly.

Done when: a `.adversaria` file can be created, written to, atomically saved, and
re-read, entirely through tests, with no UI involved yet.

## Phase 2 — app shell

- Avalonia bootstrap. Custom seamless titlebar via `ExtendClientAreaToDecorationsHint`
  — Windows only for now, Linux explicitly deferred (see below).
- `WindowState` persistence only (`Normal` / `Maximized` / `FullScreen`) — no
  position or size, by design.
- Sidebar: collapsible rail (hover-revealed toggle at the seam), nav (library /
  graph / themes), the randomized greeting header (time-based + soft + rare
  specific/easter-egg variants, picked once per session), settings dialog (name
  field live; export workspace / import workspace / export to markdown present
  but disabled).

Can run against an empty or stub library at this point — this phase is about the
chrome, not the data.

## Phase 3 — library and book detail

- Library grid view. Genre and status filter chips.
- Book detail: static metadata display (author, nationality, language, edition,
  style), reading status as the pill selector with `started`/`finished` shown
  only when relevant and editable behind a pencil toggle (not always-open
  inputs), `abandoned` reason field, optional 0–10 rating behind the same
  display/edit pattern.
- Wired to Phase 1's persistence — this is where data actually starts surviving
  a restart.

Reference the `Main.dc` and `BookDetail.dc` wireframe files for exact fields,
labels and layout.

## Phase 4 — annotations

- Collapsible "+ new annotation" composer: title (optional), custom label, page,
  independent `note` and `quote` fields (not a mode toggle — a note can carry
  either, both, or neither beyond title+label).
- Search across label, text and title. Scrollable list with a fade hint instead
  of pagination.
- Clicking a note opens it centered with the background blurred; from there, edit
  (in place), delete, and add a reply (one level of nesting, per `FORMAT.md`).

Reference `BookDetail.dc` for the exact composer and modal layout.

## Phase 5 — add a book

- Search step: Google Books + Open Library, preferring ISBN-specific lookups
  over generic title/author search (Open Library's `by_statement` field is the
  most reliable source for an accurate translator credit). Manual-entry fallback
  always available.
- Cover fetched from the search result, resampled and compressed to WebP per the
  Phase 1 pipeline.
- Form prefilled from the selected result, editable before saving; saving writes
  through to Phase 1's persistence.

Reference `NewBook.dc` for the two-step search/form flow.

## Phase 6 — connections graph

- Graph is derived at read time from `library.json` (author → nationality,
  author → each style tag on that author's books) — never persisted as its own
  structure. Derivation rule is spelled out in `FORMAT.md`.
- Node rendering: single shape (circle) for all node types, differentiated by
  border only — filled for author, solid ring for nationality, dashed ring for
  style.
- Hand-roll a simple force-directed layout (e.g. a basic Fruchterman-Reingold–
  style spring embedder) rather than pulling in a node-graph library — this is
  exactly the kind of algorithmic piece worth writing yourself here.
- Zoom/pan, node selection panel, search.

Reference `Graph.dc` for the legend, selected-node panel and layout.

## Phase 7 — themes

- Three built-in themes as compiled resources, referenced by name only from
  `state.json`: `modern-dark`, `developer-ide`, `liquid-glass`. Never serialize a
  full theme definition into the workspace file.
- `liquid-glass` uses Avalonia's own blur/compositor effects on the app's own
  rendered content — not the OS desktop behind the window.
- Selawik embedded (Regular + Bold only for now; see deferred list).

Reference `ThemeDirections.dc` for the three palettes side by side.

## Explicitly out of scope for this PoC

Don't build these unless asked — they were deliberately deferred, not forgotten:

- Linux custom titlebar (Windows ships first; Linux later, separate task)
- Actual export workspace / import workspace / export-to-markdown behavior (the
  buttons exist and are disabled; wiring them up is a later task, and markdown
  export gets easier once there's real data to serialize anyway)
- Smoke/E2E tests (unit + integration only for now, per `CLAUDE.md`)
- Selawik Semibold (would need interpolating from the design-space file; only
  worth it if a middle weight is actually missed in practice)
- Paid metadata fallbacks (ISBNdb, WorldCat) — only add if Google Books + Open
  Library prove insufficient for real gaps, don't pre-integrate them
- AOT publishing (not planned, see `CLAUDE.md`)
