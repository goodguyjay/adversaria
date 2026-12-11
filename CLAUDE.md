# adversaria

A personal, single-user book library desktop app. Cross-platform (Windows + Linux),
built from a deliberately minimal PoC. Refine scope at implementation time rather than
front-loading features; a growing backlog of known gaps per closed issue is expected
and fine.

## Stack

- .NET 10
- Avalonia 12.1.4 (pinned exact version, not a floating range)
- CommunityToolkit.Mvvm 8.4.2
- SkiaSharp (cover compression: resample to a max 800px side, re-encode as WebP; already the
  renderer under Avalonia, MIT-licensed)
- `<Nullable>enable</Nullable>` across the whole solution
- `TreatWarningsAsErrors` on `Adversaria.Core` only. Not enabled on `Adversaria.App`
  — Avalonia binding warnings are noisier there than in the domain project — but
  don't ignore warnings in the UI project either, just don't let them fail the build.
- Not AOT. This is a desktop-only app with no AOT publishing plans, now or later.
  Don't choose libraries or serialization approaches for AOT-compatibility reasons
  (e.g. no need for source-generated `System.Text.Json` contexts); reflection-based
  serialization is fine.

## Project structure

Two projects minimum:

- `Adversaria.Core` — domain and persistence logic. No reference to Avalonia or any
  UI framework. Owns the book/author/annotation model, the `.adversaria` zip
  read/write logic, atomic writes, the graph data, and any external API clients
  (Google Books, Open Library). This is the project the test suite mostly targets.
- `Adversaria.App` (or similar) — the Avalonia UI project. Depends on `Core`, never
  the other way around.

Keep this separation strict even when it's tempting to shortcut it for a small
feature; domain/presentation separation is a standing rule here, not a per-feature
judgment call.

## Code style

- Every method gets an XML doc summary — not just public ones. State *what* it
  does, not *how*. One or two sentences, no padding.
- Inline comments only for genuinely non-obvious code (a non-obvious algorithm
  choice, a workaround for a library quirk, a deliberate deviation from the obvious
  approach). If a method needs heavy comments to be understood, that's a signal the
  code itself needs to be clearer, not a reason to add more comments.
- Classes are `sealed` by default. The exception is a deliberately designed base
  class meant to be inherited (e.g. a shared ViewModel base) — that's a conscious
  choice to make at the point you write it, not the default.
- All code and all comments are in English. No exceptions.
- Don't guess at Avalonia's API surface. If there's real uncertainty about a
  method, property, or behavior, search for it (official docs, GitHub, changelog)
  before asserting it from memory — Avalonia's API has moved around across
  versions and a confident wrong answer here costs more than the search does.

## Tooling

- Formatting: CSharpier 1.3.0. Run it across the whole project whenever a feature
  is finished — every time, not only when the diff looks messy.
- Solution file: `.slnx`, not the legacy `.sln`.

## Testing

- xUnit v3 (not the classic v2 line). Add a `global.json` pinning the .NET 10 SDK:
  xUnit v3 under Microsoft Testing Platform v2 no longer supports the classic
  VSTest run mode for this kind of project, and `dotnet test` will fail without it
  the first time someone runs it cold.
- Assertions: plain `Assert.*` from xUnit. No FluentAssertions (it went commercial
  in Jan 2025 under a paid Xceed license for commercial use).
- Mocking: NSubstitute. No Moq (its 2023 SponsorLink incident, bundling sponsor
  telemetry without clear consent, is reason enough to default elsewhere even
  though it was reverted).
- Write unit and integration tests for every feature where testing is feasible,
  without waiting to be asked. Smoke/E2E tests are explicitly out of scope for now.
- Prioritize integration tests on the persistence layer (the fragmented zip +
  atomic write logic) first — it's the highest-risk code path (silent corruption of
  the whole library on a bug, vs. a cosmetic bug in a ViewModel), and it's already
  the part of the design we thought through most carefully.
- For Avalonia UI integration tests, use `Avalonia.Headless.XUnit`.
- Run the *entire* test suite before considering any feature done — not just the
  tests that touch that feature.
- If this session is connected to Rider through the Claude Code JetBrains plugin,
  Rider's own inspections (same analysis engine as ReSharper) show up as IDE
  diagnostics. Treat anything flagged there as part of "done," same as a compiler
  warning — don't rely on the compiler alone when the richer signal is available.

## Git

Never run `git commit` or `git push`. Leave the working tree ready for review;
Jay reviews and commits everything himself.

## Architecture decisions already made (follow these, don't re-litigate)

**Storage**: a single `.adversaria` file per workspace (a zip under the hood, same
model as `.docx`). Internally fragmented into separate entries — a `metadata.json`
(or a few small JSON entries) for library data, a `state.json` for UI/session state,
and each cover as its own `covers/<id>.webp` entry — never one serialized blob, so a
small edit doesn't require reserializing everything. Image entries are stored with
`CompressionLevel.NoCompression` (WebP is already compressed); JSON entries use
`CompressionLevel.Optimal`.

**Workspace location**: the `.adversaria` file lives wherever the user chooses (it is
designed to be portable), picked through the OS file picker. Only non-portable app
config (last-opened path, session snapshots) lives under `LocalApplicationData/Adversaria/`.

**Durability**: writes go to a temp file on the *same volume* as the real file, then
an atomic `File.Move(..., overwrite: true)`, never a direct write to the real file.
Separately, take one snapshot of the real file at session open (before any edits),
keep a short rotating history (last 3–5 sessions), and only delete the current
session's snapshot on clean shutdown. These solve two different problems (crash
mid-write vs. a clean-but-wrong save) and both are needed.

**Window state**: persist only `WindowState` (`Normal` / `Maximized` / `FullScreen`).
Never persist raw position or size — let the OS center the window on open. This was
simplified deliberately; don't reintroduce position/size persistence.

**Custom titlebar**: seamless custom chrome via `ExtendClientAreaToDecorationsHint`,
Windows first. Linux is explicitly deferred. When you do implement it, double-check
the current Avalonia docs for whatever API now preserves the Windows 11 snap-layout
flyout on a custom maximize button — that corner of the API has moved around across
versions.

**Theming**: themes are compiled resources shipped with the app, referenced by name
only (`"theme": "modern-dark"`) from `state.json` — never serialize a full theme
definition into the workspace file. Built-in themes: `modern-dark`, `developer-ide`,
`liquid-glass` (the last one fakes "glass" by blurring the app's *own* rendered
content via Avalonia's own compositor effects, not the OS/desktop behind the
window — real cross-platform window blur isn't reliable enough to depend on).
Base typeface is Selawik (Microsoft's open, SIL-OFL-licensed stand-in for Segoe UI;
not a pixel-perfect clone).

**Reading status model**: a book has a status of `planned` / `reading` / `finished`
/ `abandoned`. `started` and `finished` dates are month/year granularity, shown only
when relevant to the current status (no dates at all for `planned`). `abandoned`
additionally takes a free-text reason. A 0–10 rating is always optional regardless
of status.

**Annotations**: a note has an optional `title`, a free-text custom `label`, a
`page`, and *both* a `note` and a `quote` field (independent, not mutually
exclusive — either, both, or just title+label is valid). Notes support nested
replies (a note on a note). Support search across label, text and title.
