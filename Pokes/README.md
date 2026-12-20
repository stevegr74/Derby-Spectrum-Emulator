# Poke Library

`pokes.json` is the user-maintainable game and cheat library used by the Poke
Manager. The application validates the complete file before showing any entry.

On Windows, **Import .POK...** in the Library tab keeps imported cheats and
personal verification marks in `%LOCALAPPDATA%\Derby\pokes-user.json`.
It does not edit `pokes.json`. The [POK format](https://rk.nvg.ntnu.no/sinclair/faq/fileform.html)
uses bank 8 for mapped writes and value 256 to request a byte at apply time.
Restore Last uses the bytes read from the live machine before application,
not the original-value column of the imported file.

The top-level object contains `"version": 1` and a `games` array. Each game
contains a stable, unique `id`, a display `title`, optional filename `aliases`,
and one or more `pokes`. Use `models` to limit an entry to `48K` or `128K`;
omit it or leave it empty to allow both. Each poke has an `id` unique within
the game, a display `name`, an optional `description`, and a `writes` array.

Filename aliases aid discovery only; an exact checksum is the trusted automatic
match. Suggestions must match the start of the media filename, and the longest
matching title or alias wins so sequels are not confused with their parent game.
If neither is found, the manager leaves `Choose a game...` selected and does not
expose an unrelated game's pokes until the user chooses it explicitly.
Leave `sha256` empty for suggestions. Add a file's SHA-256 only after checking
that the entry's pokes work with that exact file.

Mapped writes use CPU addresses from `4000H` to `FFFFH`:

```json
{ "space": "mapped", "address": "0x8000", "value": "0x00" }
```

Physical writes use a 128K RAM bank and an offset from `0000H` to `3FFFH`:

```json
{ "space": "ramBank", "bank": 7, "offset": "0x0123", "value": "0x2A" }
```

Write `address`, `offset`, and `value` as strings in decimal or hexadecimal
using `0x`, `$`, or a trailing `H`. Use an integer from 0 to 7 for `bank`.
Each `value` must fit in a byte. Every poke needs at least one write and
cannot write to the same target twice.
