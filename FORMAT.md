# the `.adversaria` file format

A `.adversaria` file is a zip archive, same idea as `.docx`: a single file the user
sees and moves around, fragmented internally so a small edit doesn't require
reserializing the whole thing. This document defines the internal layout.
Read/write *mechanics* (atomic writes, per-entry compression level, session
snapshots) are covered in `CLAUDE.md` — this file is only the shape of the data.

We deliberately don't copy OOXML's `_rels/` relationship-indirection layer. Docx
needs it because parts can reference each other generically for extensibility; we
don't have that requirement, references here are just plain ids, which is simpler
and sufficient for a single-user file format.

## Layout

```
mylibrary.adversaria  (zip)
├── manifest.json
├── library.json
├── state.json
└── covers/
    ├── <book-id>.webp
    ├── <book-id>.webp
    └── ...
```

## `manifest.json`

Format identification and migration support. Checked before attempting to parse
`library.json`, so a future format change has somewhere to branch from.

```json
{
  "formatVersion": 1,
  "createdWith": "adversaria 0.1.0",
  "createdAt": "2026-10-23T00:00:00Z",
  "modifiedAt": "2026-10-23T00:00:00Z"
}
```

## `library.json`

The actual data: authors, books, annotations. The connections graph is **derived at
runtime** from this, not stored separately — don't persist a graph structure, it
would just be a second representation that can drift out of sync with the real one.

```json
{
  "authors": {
    "fyodor-dostoevsky": {
      "name": "Fyodor Dostoevsky",
      "nationality": "Russia"
    }
  },
  "books": [
    {
      "id": "b_01h8x3n9k2",
      "title": "Crime and Punishment",
      "authorId": "fyodor-dostoevsky",
      "originalLanguage": "russian",
      "edition": "Penguin Classics \u00b7 trans. Constance Garnett",
      "styles": ["philosophical fiction", "existentialism"],
      "status": "finished",
      "startedAt": "2026-02",
      "finishedAt": "2026-03",
      "abandonedReason": null,
      "rating": 9,
      "annotations": [
        {
          "id": "a_01h8x3nak7",
          "title": "Raskolnikov's rationalization",
          "label": "insight",
          "page": "82",
          "createdAt": "2026-10-03T00:00:00Z",
          "note": "He rationalizes the crime before he even commits it.",
          "quote": "",
          "replies": [
            {
              "id": "r_01h8x3nb01",
              "label": "cross-reference",
              "text": "Ties into the Porfiry interrogation note too.",
              "createdAt": "2026-10-04T00:00:00Z"
            }
          ]
        }
      ]
    }
  ]
}
```

Notes on the fields:

- `authors` is keyed by a slug id (lowercase, hyphenated), not an array, so a book
  references an author by id and nationality lives in exactly one place. Style is
  **not** on the author: it's per book (`White Nights` and `Crime and Punishment`
  are both Dostoevsky but can carry different style tags), so it lives on the book.
- `status` is one of `planned` / `reading` / `finished` / `abandoned`. `startedAt`
  and `finishedAt` are month-granularity strings (`"2026-03"`), not dates — there's
  no UI for day-level precision and there won't be. `abandonedReason` is only
  meaningful when `status` is `abandoned`; otherwise `null`. `rating` is `0`–`10`
  or `null`, independent of `status`.
- An annotation's `note` and `quote` are both optional strings (empty string, not
  null, when absent) and independent of each other — never model them as a single
  "kind" enum, a note can carry both at once.
- `replies` is a flat list on the annotation it belongs to. One level of nesting
  only (a reply doesn't itself have replies) — that's what the UI supports today.

**Graph derivation** (for whoever implements the graph view): for each author,
emit an author node; emit a nationality node per distinct `nationality` value
across all authors; emit a style node per distinct value across all books'
`styles` arrays. An edge connects a book's author to that author's nationality,
and to each style tag on that specific book.

## `state.json`

UI/session state. Deliberately separate from `library.json` so changing the theme
or window state doesn't touch library data at all.

```json
{
  "schemaVersion": 1,
  "theme": "modern-dark",
  "accentColor": "#cf8a5f",
  "windowState": "Normal",
  "userName": "",
  "sidebarCollapsed": false,
  "sidebarWidth": 240,
  "lastView": "library"
}
```

`theme` is a **name**, one of the built-in themes (`modern-dark`, `developer-ide`,
`liquid-glass`) — never serialize a full theme definition here, themes are
compiled resources in the app itself (see `CLAUDE.md`). `windowState` is one of
`Normal` / `Maximized` / `FullScreen`; there's no position or size field, that's
intentional. Treat any field this schema doesn't recognize yet as safe to ignore
on read and fill with a sane default — `schemaVersion` exists so a later field
addition doesn't break older files, not so older files become unreadable.

## `covers/`

One entry per book that has a cover, named `<book-id>.webp` — the book's own `id`,
no separate id needed for the cover itself. A book with no cover simply has no
matching file in this folder; check for existence, don't add a boolean flag for it
in `library.json`.
