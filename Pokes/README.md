# Poke Library

`pokes.json` is the user-maintainable game and cheat library used by the Poke
Manager. The application validates the complete file before showing any entry.

Each game contains a stable `id`, display `title`, optional filename `aliases`,
supported `models`, exact media `sha256` values, and one or more named `pokes`.
Filename aliases aid discovery only; an exact checksum is the trusted automatic
match. Suggestions must match the start of the media filename, and the longest
matching title or alias wins so sequels are not confused with their parent game.
If neither is found, the manager leaves `Choose a game...` selected and does not
expose an unrelated game's pokes until the user chooses it explicitly.

Mapped writes use CPU addresses from `4000H` to `FFFFH`:

```json
{ "space": "mapped", "address": "0x8000", "value": "0x00" }
```

Physical writes use a 128K RAM bank and an offset from `0000H` to `3FFFH`:

```json
{ "space": "ramBank", "bank": 7, "offset": "0x0123", "value": "0x2A" }
```

Numbers may be decimal or hexadecimal using `0x`, `$`, or a trailing `H`.
Every poke must contain at least one write, and a poke cannot write the same
target twice.

The shipped catalogue combines exact-image definitions with conservative
filename-suggested additions awaiting local release validation. The Ocean 128K
RoboCop infinite-lives entry and the 128K Turbo Out Run timer poke have been
verified during gameplay. Sources include
[World of Spectrum Hackers Anonymous](https://worldofspectrum.net/hackersanon/)
and contributor submissions to The Tipshop, including
[Cabal](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Cabal),
[Turbo Out Run](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Turbo%20Out%20Run),
[Pietro Bros](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Pietro%20Bros),
[Universal Hero](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Universal%20Hero),
[Army Moves](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Army%20Moves),
and [Navy Moves](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Navy%20Moves).
Exact-image entries use the media checksums recorded in `pokes.json`. Suggested
entries use published fixed values and may require local release validation.
Apply part-specific pokes only after that part has loaded.

Recent suggestions also draw on The Tipshop's published POKE tables, including
[1942](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=1942),
[Freddy Hardest](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Freddy%20Hardest),
[Game Over](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Game%20Over),
[Gauntlet](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Gauntlet),
[Ghouls 'n' Ghosts](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Ghouls%20%27n%27%20Ghosts),
[Stunt Car Racer](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Stunt%20Car%20Racer),
and [Super Cars](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Super%20Cars).
Use the entry for the named model, part, or release. These suggestions have
no trusted media checksums and have not been verified in local gameplay.

The Spy Hunter, Zynaps, and Zzoom entries use the supplied `.POK` files as
filename suggestions. In 48K gameplay, Infinite Lives and Immunity were verified
with `ZYNAPS.TAP`, and Infinite Lives was verified with `ZZOOM.TAP`. Restoring each
poke recovered the original bytes and normal life loss.
No compatible release has been confirmed for Spy Hunter's 255-lives poke.
The original, Erbe, Erbe Serie Leyenda, Kixx, and `SPYHUNTE.TAP` copies reset to
BASIC when starting a game with it applied. Applying it during gameplay also
resets the original TZX and TAP. Do not use it on these copies.
The other [published Spy Hunter pokes](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Spy%20Hunter)
are separate suggestions, not replacements verified on those copies.
Filename-only matches remain suggestions and are never treated as trusted
automatic matches.

Everyone's a Wally includes four mapped-write suggestions from the supplied
`WALLY.POK`: Immunity, Change anywhere, Stop other characters moving, and
Oil-can bug fix. The set has no trusted release checksum.

The newer [Chuckie Egg](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Chuckie%20Egg),
[Dragon Ninja](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Dragon%20Ninja),
and [Platoon](https://www.the-tipshop.co.uk/cgi-bin/info.pl?name=Platoon)
entries also use The Tipshop's published values. The DragonNinja entries are
for the named tape editions, not the +3 disk. The Platoon entries are for
Level 1 only. The original Mugsy is the bonus game on Mugsy's Revenge Side B;
use the separate Revenge entries only for Side A.

When extending the catalogue, record the exact media checksum, confirm the
target bytes belong to the expected release, and then verify the resulting game
behavior. Do not assign a poke to another tape or snapshot merely because its
filename names the same game.
