# Verified Games And Media

This is the emulator's living manual compatibility record. An entry means the
listed media reached the stated checkpoint on this project; it does not imply
that every level, control path, or hardware edge case has been tested.

**Status:** ⚪ Grey / Untested · 🔴 Red / Not working · 🟠 Orange / Partial · 🟢 Green / Verified

## Tape Images

Instant tape loading coverage is explicit where recorded. An entry that doesn't
name the setting does not establish that both settings were tested.

| Status | Title / release | Format | Verified checkpoint and notes |
| :---: | --- | --- | --- |
| 🟢 | 3D Starstrike (Realtime original) | `.tzx` | The tape stops at the control-selection handoff. Selecting keyboard and Easy starts cockpit combat in stock 48K and original 128K |
| 🟢 | 720 Degrees (Kixx) | `.tzx` | Loading completes and ends the tape cleanly at the stable control-selection screen |
| 🟢 | Agent X (Mastertronic original) | `.tzx` | Protected loading completes, ends the tape cleanly, and reaches the illustrated title prompt |
| 🟢 | Airwolf (Elite and Encore) | `.tzx` | Both releases complete loading, end the tape cleanly, and reach the illustrated title screen |
| 🟢 | Airwolf 2 (Encore) | `.tzx` | Protected loading completes, ends the tape cleanly, and reaches the stable options/high-score screen |
| 🟢 | Alien (Mind Games) | `.tzx` | Loading completes, ends the tape cleanly, and reaches the illustrated title screen |
| 🟢 | Aliens: Neoplasma (SaNchez Crew, English) | `.tap` | Standard loading ends cleanly on original 128K. Selecting Play Game reaches the opening playable area. Stock 48K displays the expected `128K ONLY` screen |
| 🟢 | Amaurote (MAD) | `.tzx` | Loading completes, ends the tape cleanly, and reaches the stable title screen |
| 🟢 | Andy Capp (Alternative) | `.tzx` | Loading completes, ends the tape cleanly, and reaches the control-selection menu |
| 🟢 | Ant Attack (Quicksilva original) | `.tap`, `.tzx` | Both editions complete loading and reach the gender-selection prompt; the TAP safely defers its `LOAD CODE : RUN` control flow to the real ROM path |
| 🟢 | APB (Hit Squad) | `.tzx` | ROM-driven protected loading reaches the ownership prompt and advances to the complete APB title screen |
| 🟢 | Army Moves (Imagine, 48K and 128K) | `.tzx` | Part 2 reaches playable Phase 5 jungle with responsive keyboard movement in stock 48K and original 128K. In 48K, the tape stops at its recorded marker after Part 1 loads. Select `4 - LOAD`, enter `27351`, then press Play once to load Part 2; the tape reaches end and stays there in gameplay. In 128K, the initial load ends the tape; select `4 - PLAY 2ND` and enter the same code to switch parts without resuming playback. Select `3` to start Part 2 from its menu |
| 🟢 | Arkanoid (Imagine) | `.tzx` | Protected loading completes and gameplay runs without the previously observed ship flicker; sound behavior and timing compare closely with JSspeccy, although JSspeccy has a slightly warmer timbre |
| 🟢 | Arkanoid (Hit Squad) | `.tzx` | LOAD capability gating falls back to the real-ROM protected path; loading reaches gameplay and beam-aware rendering eliminates the previously observed ship flicker |
| 🟢 | Arkanoid II (Speedlock 4, 48K and 128K) | `.tzx` | Each edition completes protected loading in its matching model (stock 48K or original 128K). The tape ends automatically and stays ended through the high-score screen and into Round 1, where the paddle responds to keyboard input |
| 🟢 | Athena (Imagine, 48K and 128K) | `.tzx` | Both protected editions complete pulse loading, stop at their final markers, and reach the stable title screen; loader synchronization holds remain internal rather than appearing as transport pauses |
| 🟢 | Automania (Mikro-Gen) | `.tzx` | Stock 48K reaches tape end with Instant On and Off. The opening assembly floor was verified with Instant On (`Automania.tzx`) |
| 🟢 | Back to Skool (Alternative and Microsphere original) | `.tzx` | Both releases complete native ROM loading, end the tape cleanly, and reach their active demonstration screens |
| 🟢 | Basket Master (Imagine) | `.tzx` | Stock 48K stops at the recorded marker. Player selection starts a timed one-player basketball match; the CPU scores and the clock advances (`Basket Master (Imagine).tzx`) |
| 🟢 | Batman | `.tzx` | Chained BASIC and protected loading complete; game runs |
| 🟢 | Batman: The Caped Crusader: A Bird in the Hand | `.tap` | In stock 48K and original 128K, press Enter when the tape stops on the loading artwork. The final record resumes automatically and the tape reaches End. Select keyboard with `1` to enter the Batcave; movement works in both modes (`Batman - A Bird in the Hand.tap`). |
| 🟢 | Batman: The Caped Crusader: A Fete Worse Than Death | `.tap` | Tape ends cleanly in stock 48K and original 128K. Keyboard selection starts gameplay in the opening cave (`Batman - A Fete Worse than Death!.tap`) |
| 🟢 | Beach-Head (Americana and US Gold original) | `.tzx` | Both reach the main menu and start the one-player fleet map in stock 48K after name entry. The Americana release stops automatically; the US Gold original ends its tape (`Beach Head (Americana).tzx`, `Beach-Head (US Gold, OR).tzx`) |
| 🟢 | Beach-Head II (Americana, sides 1 and 2) | `.tzx` | In stock 48K with Instant tape loading On and Off, Side 1 reaches tape end and plays the opening Allied assault. Helicopter steering and paratrooper drops respond to input. Inserting Side 2 leaves it stopped and preserves the running game; manual Play does not interrupt gameplay. Side 2 repeats Side 1's final CODE record byte for byte and contains no separate continuation data (`Beach Head II (Americana) s1.tzx`, `Beach Head II (Americana) s2.tzx`) |
| 🟢 | Bear Grud | `.tap` | Loading reaches the control-selection menu and remains stable through an extended execution soak |
| 🟢 | Big Ben Strikes Again (original) | `.tzx` | Stock 48K reaches tape end. Press `1` at the main menu to enter the opening platform stage with active hazards (`Big Ben Strikes Again (orig. release).tzx`) |
| 🟢 | Black Lamp (Bleepload) | `.tzx` | Stock 48K stops automatically after the initial load and starts the opening timbered room, with enemy and player activity while the tape is stopped (`Black Lamp [Bleepload].tzx`) |
| 🟢 | Blade Runner (CRL TZX) | `.tzx` | In stock 48K and original 128K, the tape ends before the unskippable beeper intro finishes. The loading artwork stays up for about 74 seconds at normal speed before the control prompt. Choose `N` to keep the default keys, then use `0` for Fire and `5`–`8` to fly the skimmer on the live city map (`Blade Runner.tzx`) |
| 🟢 | Blade Runner (TAP) | `.tap` | In stock 48K and original 128K, press a key after tape end to leave the illustrated screen and open the control prompt. Default keys move the skimmer on the live city map, and redefining the five controls also works (`BLADERUN.TAP`) |
| 🟢 | Blood Brothers | `.tzx` | In stock 48K with Instant tape loading On and Off, the tape stops at the module menu. Press `1` and then `F5` to load Module 1. The tape stops at the next recorded marker without consuming Module 2. Press Enter at the start prompt; keyboard movement works at the mine entrance with the tape stopped. Modules 2 and 3 were not tested (`Blood Brothers.tzx`) |
| 🟢 | Blue Thunder (Encore) | `.tzx` | Tape reaches end in stock 48K and original 128K. Selecting Kempston with `2` and pressing Fire starts Mission 1. The helicopter lifts off the carrier and responds to altitude control (`Blue Thunder (Encore).tzx`). |
| 🟢 | Blue Thunder (Richard Wilcox original) | `.tzx` | Tape reaches end in stock 48K and original 128K. Selecting Kempston with `2` and pressing Fire starts Mission 1. The helicopter lifts off the carrier and responds to altitude control (`Blue Thunder (Richard Wilcox, OR).tzx`). |
| 🟢 | BMX Racers (Mastertronic original) | `.tzx` | Normal loading uses the ROM for the CODE transfer that overlaps BASIC workspace. In stock 48K and original 128K the tape ends at the instructions, keyboard input starts the race, and the game records a score (`BMX Racers (Mastertronic, OR).tzx`) |
| 🟢 | Bobby Bearing (Edge) | `.tzx` | In stock 48K and original 128K, the tape ends at the animated control selector. With Keyboard selected, press the digit `0` to start. Bobby responds to movement in the opening isometric room and the game timer counts down with the tape ended (`Bobby Bearing.tzx`) |
| 🟠 | Bobsleigh (Byte Back) | `.tzx` | In stock 48K and original 128K, uninterrupted playback misses the final record's pilot while the game draws the control selector. With the selector visible and the final record still playing, stop the tape, seek back to the start of that record, and play again. Both modes then reach tape end and run a timed Breuil-Cervinia race through the in-game crash report (`Bobsleigh (Byte Back).tzx`) |
| 🟠 | Bobsleigh (Digital Integration) | `.tzx` | 48K reaches the security-code screen at tape end. Original 128K stalls in the loader; racing not verified on this tape (`Bobsleigh (Digital Integration).tzx`) |
| 🟠 | The Boggit (CRL, sides 1 and 2) | `.tzx` | Both sides reach the illustrated title and stop at a recorded marker in stock 48K. The continuation and saved-position handoff remain unverified (`The Boggit - Side 1.tzx`, `The Boggit - Side 2.tzx`) |
| 🟢 | Bomb Jack (Encore and Elite) | `.tzx` | Both tapes end in stock 48K. One-player start reaches the first bomb-collection stage with the pyramid backdrop (`Bomb Jack (Encore).tzx`, `Bomb Jack.tzx`) |
| 🟢 | Bomb Jack II (Encore) | `.tzx` | Stock 48K reaches tape end and starts the first playable platform screen in one-player mode (`Bomb Jack 2 (Encore).tzx`) |
| 🟢 | Bored of the Rings (Silversoft, Side A) | `.tzx` | In stock 48K and original 128K, Part 1 stops on the loading artwork at the first recorded marker. Press Enter to continue without resuming the tape. The opening text matches the Part 1 snapshot, and commands advance Fordo from the party tent to the road with Part 2 still unread. Part 2 was not tested (`Bored Of The Rings (Silversoft) Side A.tzx`) |
| 🟠 | Bored of the Rings (Silversoft, Side B) | `.tzx` | Normal Load Tape leaves the tape mounted and stopped at the stock 48K BASIC screen. Part 3 loading and the password handoff from Side A remain unverified (`Bored Of The Rings (Silversoft) Side B.tzx`) |
| 🟢 | Booze Up | `.tzx` | Interactive BASIC loading remains under real-ROM control, reaches the loaded program, and detects the terminal tape state correctly |
| 🟢 | Bruce Lee (Americana Speedlock 2, US Gold Speedlock 1, and TAP) | `.tap`, `.tzx` | All three tapes end in stock 48K and reach the opening room after Enter at the options screen. The original and Americana tapes respond to keyboard movement in the room (`Bruce Lee (US Gold, Speedlock 1).tzx`, `Bruce Lee (Americana, Speedlock 2).tzx`, `Bruce Lee.tap`) |
| 🟢 | Bubble Bobble (Hit Squad) | `.tzx` | Stock 48K reaches tape end, accepts control selection, and starts one-player Round 1 (`Bubble Bobble (Hit Squad).tzx`) |
| 🟢 | Buck Rogers: Planet of Zoom | `.tap`, `.tzx` | Both tapes reach tape end in stock 48K. The control menu advances to the first timed flight with gates and the cockpit HUD (`Buck Rogers - Planet Of Zoom.tap`, `Buck Rogers - Planet Of Zoom.tzx`) |
| 🟢 | Bugsy (CRL original, Side 1) | `.tzx` | Stock 48K reaches tape end and plays the introduction. Accept the scripted retry prompt to start; `I` returns the starting inventory. The `(1)` file is byte-identical (`Bugsy (CRL, OR) s1.tzx`, `Bugsy (CRL, OR) s1 (1).tzx`) |
| 🟢 | Bugsy (CRL original, Side 2) | `.tzx` | Stock 48K reaches tape end and accepts the Part 2 password, opening the hotel room. The password was not earned through a complete Side 1 playthrough. The `(1)` file is byte-identical (`Bugsy (CRL, OR) s2.tzx`, `Bugsy (CRL, OR) s2 (1).tzx`) |
| 🟢 | Cabal | `.tzx` | Both editions reach the player-selection menu through real-ROM bootstrap; 48K stops at its first multiload marker, while 128K completes and ends the tape cleanly |
| 🟢 | Call Me Psycho (original) | `.tzx` | Tape ends in stock 48K and original 128K. Keyboard selection and `0` start gameplay in the opening brick room (`Call Me Psycho.tzx`). |
| 🟢 | Call Me Psycho (alternate TAP) | `.tap` | Tape reaches End in stock 48K and original 128K. Space opens the control menu; select keyboard with `1` and start with `0`. Left and right movement work in the opening brick room in both modes (`CALPSY.TAP`). |
| 🟢 | Camelot Warriors (Dinamic, Spanish) | `.tzx` | The unmodified tape loads to completion in stock 48K and original 128K. Keyboard input starts the forest stage with the tape at end (`Camelot Warriors (Dinamic, OR, Spanish).tzx`). |
| 🟠 | Camelot Warriors (Mastertronic) | `.tzx` | Both modes reach tape end. Press `1` for keyboard and `0` to start the forest stage. In original 128K, leaving the game idle after loading can reset to BASIC; the same reset occurs in Fuse with tape traps disabled. Use stock 48K or the Spanish Dinamic tape for a reliable start (`Camelot Warriors (Mastertronic).tzx`). |
| 🟢 | Captain America | `.tzx` | Protected loader completes; game runs |
| 🟢 | Captain Blood | `.tap` | Verified in both 48K and 128K modes; the complete tape loads, transport ends automatically, and the game reaches its cockpit screen |
| 🟢 | Carmania (original and duplicate filename) | `.tzx` | The two files are byte-identical. In stock 48K and original 128K, pressing a key at the score prompt starts a new timed driving run. |
| 🟢 | Carrier Command (original) | `.tzx` | The 128K-only release reaches tape end on original 128K. The manual-word challenge accepts the correct answer and the Action Game starts at Taksaven. |
| 🟢 | Castle Master (original) | `.tzx` | Stock 48K and original 128K reach the character selector. Choosing the Prince and pressing Enter starts outside the castle; movement and turning change the view. |
| 🟢 | Castle Master II: The Crypt (compilation) | `.tap` | Press Space at the title to continue loading. The tape ends in stock 48K and original 128K; choose keyboard and press Enter to begin in the crypt. The 3D view responds to movement and turning. |
| 🟢 | Castlevania: Spectral Interlude v1.1 | `.tap` | 128K: tape stops automatically at the stop-tape prompt; press a key, then select New Game and a difficulty to enter gameplay. 48K is not supported by this release (`castlevania_si_en v1.1.tap`) |
| 🟢 | Cauldron (original and Silverbird/Cyberlode 1.1 releases) | `.tzx` | Both releases reach their complete title/control screens; standard-speed custom flags below `0x80` retain the required long pilot tone |
| 🟢 | Cauldron II (Erbe, original, and Silverbird/Cyberlode releases) | `.tzx` | All three releases reach the control-selection menu and remain stable; malformed accelerated expressions in the Cyberlode loader fall back before execution |
| 🟢 | Cesta Bojovnika (Slovak original) | `.tzx` | Tape ends in stock 48K and original 128K. Choose keyboard and start from the menu; the player moves in the opening forest scene in both modes. |
| 🟢 | Chain Reaction (48K and 128K original TZX and TAP) | `.tzx`, `.tap` | Both releases of each format reach the timed containment room on their matching models. The player moves in the room using the Spectrum +2 control option. |
| 🟢 | Chase HQ (Portuguese, sides 1 and 2) | `.tzx` | Its noncanonical protected BASIC layout starts through the native ROM in both machine modes. The 48K multiloader reaches active Stage 1 gameplay and loads Stage 2 after a manual tape resume. For the complete 128K load, manually resume side 1 at its explicit stage markers, replace it with side 2 after side 1 ends, and let the two leading 16K bank records load; transport then stops automatically and the stable title/options screen is reached |
| 🟢 | Chiller (Mastertronic original and TAP) | `.tzx`, `.tap` | Both images reach tape end in stock 48K and original 128K. Selecting keyboard starts the Forest stage with active enemies and energy display. |
| 🟢 | Cholo (original, protected) | `.tzx` | Tape ends in stock 48K and original 128K. Selecting keyboard opens the robot interface and draws the first wireframe scene (`Cholo (orig. release, prot.).tzx`). |
| 🟢 | Chronos (Mastertronic original and TAP) | `.tzx`, `.tap` | Both copies reach tape end and enter the first scrolling stage in stock 48K and original 128K. Open the controls menu, select keyboard, and press `5` to start (`Chronos (Mastertronic, OR).tzx`, `Chronos.tap`). |
| 🟢 | Chubby Gristle (Bug-Byte Premier) | `.tzx` | Stock 48K and original 128K reach tape end and the control menu. Picking keyboard starts the first room; movement and jumping respond in both modes. The native ROM creates the BASIC string that holds the tape loader. |
| 🟢 | Chubby Gristle (alternate TAP) | `.tap` | In stock 48K and original 128K, press Space at the loading picture. The tape resumes from the next record and ends cleanly. Keyboard selection starts the first room, with responsive movement and jumping. |
| 🟢 | Chuckie Egg (A&F original, Pick'n'Choose and TAP) | `.tap`, `.tzx` | Normal Load Tape runs the BASIC autorun through the ROM on all three copies. In stock 48K and original 128K, the tape ends without manual resume, and `S` then `1` starts timed Level 1 gameplay (`Chuckie Egg (A&F, OR).tzx`, `Chuckie Egg (Pick'n'Choose).tzx`, `Chuckie Egg.tap`) |
| 🟢 | Chuckie Egg 2 (A&F original) | `.tzx` | Stock 48K and original 128K reach tape end. Advance through the instructions, then press `P` at the high-score menu to start in the opening street. |
| 🟢 | City Slicker (original) | `.tzx` | In stock 48K and original 128K, Enter at the title starts a player-controlled run rather than the attract demo. Movement and jumping respond in the opening rooms. |
| 🟢 | Classic Adventure 1 (Abersoft) | `.tzx` | In stock 48K and original 128K the parser accepts `EAST` from the roadside and moves inside the building (`Classic Adventure 1 (Abersoft).tzx`). |
| 🟢 | Cliff Hanger | `.tzx` | Loading reaches the control-selection menu and remains stable |
| 🟢 | Cobra (Hit Squad and Ocean original releases) | `.tzx` | Both releases complete loading and reach the stable opening credit sequence |
| 🟢 | Codename Mat (Micromega original) | `.tzx` | In stock 48K and original 128K, selecting the controls and difficulty starts the cockpit simulation (`Codename Mat (Micromega, OR).tzx`). |
| 🟢 | Codename Mat II (original) | `.tzx` | The unmodified tape ends at the control menu in stock 48K and original 128K. Selecting keyboard and starting enters the cockpit; throttle input changes the speed readout in both modes (`Codename Mat II (orig. release).tzx`). |
| 🟢 | Coliseum (Topo Soft original, Spanish) | `.tzx` | The tape ends and the keyboard option starts the opening arena in stock 48K and original 128K. The player and opponents render in the arena (`Coliseum (Topo Soft, OR, Spanish).tzx`). |
| 🟢 | Colosseum (Kixx, English) | `.tzx` | The tape ends and the keyboard option starts the opening arena in stock 48K and original 128K (`Colosseum (Kixx, English).tzx`). |
| 🟢 | Contact Sam Cruise (original release) | `.tzx` | Tape ends cleanly and keyboard input moves Sam from the opening street into a building in stock 48K and original 128K (`Contact Sam Cruise (orig. release).tzx`) |
| 🟢 | Count Duckula (Alternative original) | `.tzx` | The tape ends in stock 48K and original 128K. Advance through the credits and select keyboard with `A` to enter the first timed pyramid room. |
| 🟢 | Crack Down (Kixx, sides 1 and 2) | `.tzx` | In stock 48K and original 128K, Side 1 reaches the Side 2 request after control selection. Inserting Side 2 without resetting, playing it, and pressing Space at the stop prompt starts the first mission. Player Two moves and fires, spending ammunition and scoring a hit. |
| 🟢 | Crazy Cars (Hit Squad and Titus original) | `.tzx` | Both tapes reach end in stock 48K and original 128K. The first race responds to acceleration and steering, and the speed and score counters advance. |
| 🟠 | Crazy Cars (1985, JB) | `.tap` | The separate `CRAZYCAR.TAP` reaches its score/vehicle screen in both modes. It is not the Titus racing game; gameplay has not been confirmed. |
| 🟢 | Crazy Cars II (original) | `.tzx` | Tape reaches end in stock 48K and original 128K. The Montrose-to-Denver run responds to acceleration and steering; leaving the road causes a crash. |
| 🟢 | Dan Dare (original and Ricochet releases) | `.tzx` | Both releases stop tape playback and enter gameplay in 48K and 128K. Ricochet uses the native ROM tape loader in 128K, so it takes longer to load |
| 🟢 | Dan Dare II: Mekon's Revenge | `.tzx` | The generalized-pulse recording boots through the real ROM loader and reaches tape end in 48K and 128K. Selecting Dan from the player menu reaches the playable opening area in both modes |
| 🟢 | Danger Mouse in Double Trouble (original release) | `.tzx` | Normal Load Tape keeps the initial stack intact until BASIC relocates it. The tape ends and keyboard controls start the jungle stage in stock 48K and original 128K (`Danger Mouse - In Double Trouble (orig. release).tzx`) |
| 🟢 | Danger Mouse in Making Whoopee | `.tap` | Normal Load Tape now runs the BASIC `PRINT USR` handoff through the ROM. In stock 48K and original 128K the tape ends, Space starts the maze and the Whoopee counter reaches 1 (`DANGRMMW.TAP`) |
| 🟢 | Danger Mouse in The Black Forest Chateau (original, Side A) | `.tzx` | Tape ends in stock 48K. The story advances through the flight sequence to interactive choices outside the log cabin (`Danger Mouse in The Black Forest Chateau (orig. release) Side A.tzx`) |
| 🟢 | Danger Mouse in The Black Forest Chateau (original, Side B) | `.tzx` | Loads separately in stock 48K and reaches tape end. Entering the skeleton's bone number opens the cage, and the adventure continues through the dungeon choices into the maze (`Danger Mouse in The Black Forest Chateau (orig. release) Side B.tzx`) |
| 🟠 | Dark Castle (TAP) | `.tap` | Stock 48K loads normally. Windows **Instant tape loading** reaches the title without a seek; first-room gameplay verified in both 48K and original 128K with the tape at end. With instant loading off, original 128K misses the final record's pilot during continuous playback; seek to the start of that record and play it again without resetting (`Dark Castle.tap`). |
| 🟢 | Dark Fusion | `.tap` | Select keyboard with `4` and start with `6`. Both models enter the opening stage; 48K stops automatically after loading and original 128K reaches tape end (`Dark Fusion.tap`). |
| 🟢 | Dark Sceptre (Firebird original) | `.tzx` | Stock 48K and original 128K reach tape end. Select keyboard and Play to reach the first-day scene and Orders display (`Dark Sceptre (Firebird, OR).tzx`). |
| 🟢 | Bubble Bobble (Firebird original) | `.dsk` | The +3 Loader boots from read-only drive A:. Control and player selection start Round 1 (`Bubble Bobble (Firebird, OR).dsk`) |
| 🟢 | Dark Side (original release) | `.tzx` | Tape ends in stock 48K. Keyboard controls start the Regulus mission and change the player's position and heading (`Dark Side (orig. release).tzx`) |
| 🟢 | Dark Star (Design Design original) | `.tzx` | In stock 48K and original 128K, the first recorded stop is preserved. Starting from the title advances to the cockpit without resuming the tape. Later records were not tested (`Dark Star (Design Design, OR).tzx`). |
| 🟢 | Dark Star (Firebird) | `.tzx` | Tape ends and the title commands start the cockpit sequence in stock 48K and original 128K (`Dark Star (Firebird).tzx`). |
| 🟢 | Darkman (original, Side 1) | `.tzx` | Original 128K reaches gameplay and stops the tape after loading Side 1. The [original loading instructions](https://spectrumcomputing.co.uk/zxdb/sinclair/entries/0001266/Darkman%28EN%29.txt) specify 128K-only for cassette; stock 48K halts after loading and is not a supported configuration (`Darkman (orig. release) Side 1.tzx`). |
| 🟢 | Darkman (original, Side 2) | `.tzx` | On original 128K, use **Change Tape** at the in-game Part 2 prompt, then Play. The unmodified side reaches tape end and prompts for Fire; gameplay resumes in the photo session and advances to the Level 4 briefing. The built-in level skip was used to reach the swap from Side 1; no snapshot or memory patch was used (`Darkman (orig. release) Side 2.tzx`). |
| 🟢 | Days of Thunder (original) | `.tzx` | Stock 48K and original 128K advance past the credits into Daytona 500 qualifying. Keyboard acceleration and steering were verified on the track in both modes. The tape stops automatically in 48K and reaches tape end in 128K; neither mode needs a manual resume (`Days Of Thunder (orig. release).tzx`). |
| 🟠 | Deus Ex Machina | `.tzx`, `.tap` | The local TZX contains only Part 1. In stock 48K and original 128K, mount the [archived TAP](https://worldofspectrum.net/item/0001373/) stopped at the side-change prompt and play its final record without resetting. Both modes load Part 2 and reach the closing credits. The soundtrack is a separate recording, not audio generated by the game; cue it manually using the [original instructions](https://worldofspectrum.net/pub/sinclair/games-info/d/DeusExMachina.txt). Sampled opening cues matched, but the archived Part 1 audio ended about 30 seconds before the swap prompt in both modes. Full soundtrack synchronisation remains unconfirmed. |
| 🟢 | Devil's Crown (original) | `.tzx` | Select keyboard with `1`, then press Caps Shift at the fire prompt. In stock 48K and original 128K, the player moves into the lower-deck rooms and scores. |
| 🟢 | Doc the Destroyer (original) | `.tzx` | In stock 48K and original 128K, confirming keyboard starts a run that advances through to its Game Over screen (`Doc The Destroyer (orig. release).tzx`). |
| 🟢 | Donkey Kong (Erbe) | `.tzx` | Custom loader completes without corrupting the loading screen; game runs |
| 🟢 | Donkey Kong (Ocean original, Alkatraz protection) | `.tzx` | Protected loading reaches the stable game/control menu |
| 🟢 | DragonNinja (Imagine original, 48K and 128K) | `.tzx` | The 48K edition resumes automatically to load Level 1 and stops at its next recorded marker. The original 128K edition runs to tape end. Both reach timed first-stage gameplay with keyboard controls (`DragonNinja (Imagine, OR) 48k.tzx`, `DragonNinja (Imagine, OR) 128k.tzx`) |
| 🟢 | Dream Warrior (original) | `.tzx` | Stock 48K and original 128K reach tape end and start the first stage. `Z` and `X` move the player left and right and scroll the arena (`Dream Warrior (orig. release).tzx`). |
| 🟢 | Dream Warrior (128K TAP) | `.tap` | On original 128K, press Space to dismiss the loading picture, then press Space again at the title to start. First-stage movement and scrolling match the original TZX and snapshots. The tape stays at end during play (`DREAM 128K.TAP`). |
| 🟢 | Driller (original release) | `.tzx` | Tape ends in stock 48K. The original manual-word challenge accepts the correct answer; keyboard input starts the Amethyst mission and changes the viewpoint (`Driller (orig. release).tzx`) |
| 🟢 | Dun Darach (Gargoyle original and Rebound) | `.tzx` | Both editions finish the ROM-driven load and reach the options menu in stock 48K and original 128K. Tape transport reaches Ended. Selecting option 1 enters the city, and walking scrolls the street. |
| 🟢 | Dustin (English) | `.tap` | In stock 48K the tape stops before the following record. Starting a game reaches the prison cell and keyboard input changes the view. Later records were not tested (`DUSTIN (English).TAP`) |
| 🟢 | Dynamite Dan (original release) | `.tzx` | Loading reaches the stable control-selection menu |
| 🟢 | Dynamite Dan II (Mirrorsoft original) | `.tzx` | Loading reaches the stable title screen |
| 🟢 | Everyone's a Wally (original TZX and Wally TAP) | `.tzx`, `.tap` | Stock 48K and original 128K reach tape end on both images. Press `3` for keyboard and `4` to start; movement around the town-square fountain responds to input. |
| 🟢 | Exolon | `.tap`, `.tzx` | Both formats reach gameplay with keyboard controls in 48K and original 128K, with the tape at end |
| 🟢 | Exploding Fist+ (original) | `.tzx` | The protected load reaches the title and tape end in stock 48K and original 128K. In both modes, a one-player bout accepts left and right movement and attacks register hits and score points (`Exploding Fist+ (orig. release).tzx`). |
| 🟢 | Express Raider (original) | `.tzx` | Stock 48K and original 128K stop at the recorded marker. Choose a controller, resume the tape once, then confirm the controller in the game. The tape ends and the opening Gold City fight accepts input. Original 128K uses 48 BASIC for the loader without changing the hardware model. |
| 🟢 | Fairlight (48K Release 1 and original 128K Alkatraz) | `.tzx` | The 48K Release 1 tape in stock 48K and the original 128K tape in original 128K both finish loading and reach tape end. In both versions, Isvar moves through the opening courtyard and crosses the doorway into the stairwell. |
| 🟢 | Fairlight (ABC Soft 48K and 48K Release 2) | `.tzx` | Both tapes reach end in stock 48K. Isvar crosses the opening courtyard and enters the stairwell. |
| 🟢 | Fairlight (128K and 48K TAP copies) | `.tap` | Both tapes reach end on their named models. Isvar crosses the opening courtyard and enters the stairwell. |
| 🟢 | Fairlight II (original 128K Alkatraz) | `.tzx` | Original 128K finishes loading and reaches tape end. Starting from the title, Isvar moves through the opening area and into the next forest room. |
| 🟠 | Fairlight II (original 48K Alkatraz) | `.tzx` | Stock 48K loads Part 1, and Isvar moves from the opening area into the next forest room. Continuous playback reaches tape end but runs past Part 2 before the game requests it. Stop the tape in the gap after Part 1 to leave Part 2 unread, as the [original instructions](https://www.esp32rainbow.com/games/11261) advise. Playing through the later Part 2 handoff is unverified. |
| 🟢 | Fairlight: A Prelude | `.tap` | Loading reaches the illustrated title screen and remains stable |
| 🟢 | Fantasia (Rabbit original) | `.tzx` | Stock 48K reaches tape end and starts the space-invader wave with Instant On and Off. The tape ends much earlier with Instant On (`Fantasia (Rabbit, OR).tzx`) |
| 🟢 | Fernandez Must Die | `.tap` | The tape ends in stock 48K and original 128K. Start a one-player run with `1`; the Sinclair controls move the player and fire in the opening area. |
| 🟢 | Feud (Bulldog original release) | `.tzx` | Loading reaches the control-selection menu and remains stable |
| 🟢 | Firefly | `.tzx` | Stock 48K and original 128K finish loading and reach tape end. Both enter an occupied sector from the map and accept ship movement and fire in the scrolling combat area. |
| 🟢 | Firelord (Players) | `.tzx` | Stock 48K and original 128K reach the control menu. Choose keyboard with `4` and start with `0`; movement responds in the opening woodland area. |
| 🟢 | Firestorm (Noexus original) | `.tzx` | Stock 48K and original 128K reach tape end and the opening lift. Sinclair fire opens the lift choices, and the player responds to movement beside the lift after exiting the menu. Later floors were not checked. |
| 🟢 | Fist II (Mastertronic Plus) | `.tzx` | Stock 48K and original 128K finish loading and reach tape end. With Kempston selected, movement scrolls the jungle and reaches an interior room; directional fire performs kicks in both modes. |
| 🟢 | Flunky (Piranha and MAD/Alternative) | `.tzx` | Both releases end playback and accept movement in the starting room on stock 48K and original 128K. The protected BASIC chain runs under the native ROM, using the compatible 48 BASIC workspace when the loader calls an absolute address in its own program (`Flunky.tzx`, `Mad Flunky (Alternative).tzx`) |
| 🟢 | Football Manager | `.tzx` | Playback ends; club, difficulty and team setup advance to a league fixture and animated match highlights in stock 48K and original 128K |
| 🟢 | Frankie (original Speedlock 1 release) | `.tzx` | Protected Speedlock pulse playback completes in both machine modes, ends the tape cleanly, reaches the joystick-selection menu, and accepts input into keyboard definition |
| 🟢 | Freddy Hardest (Imagine archive, Parts 1 and 2) | `.tzx` | Both unmodified recordings from the [World of Spectrum archive](https://worldofspectrum.net/item/0001860/) stop at their recorded markers and reach gameplay in stock 48K and original 128K. Part 1 reaches the moon surface; Part 2 accepts its access code and enters the base (`Freddy Hardest (Imagine archive) - Part 1.tzx`, `Freddy Hardest (Imagine archive) - Part 2.tzx`) |
| 🔴 | Freddy Hardest (copies with silent decryption gap, Parts 1 and 2) | `.tzx` | These copies replace the decryption pulse sequence with a 26.5-second pause. The loader detects no EAR edges and resets to BASIC in stock 48K and original 128K (`Freddy Hardest - Part 1.tzx`, `Freddy Hardest - Part 2.tzx`) |
| 🟢 | Friday the 13th (Domark original and Bug-Byte) | `.tzx` | Both releases pause at the BASIC control prompt in stock 48K and original 128K. After an extended wait, select keyboard, then press Space at the title artwork. The ROM resumes the tape and reaches gameplay with responsive movement |
| 🟢 | Frost Byte (Mikro-Gen original) | `.tzx` | Tape reaches end in stock 48K and original 128K. Kempston starts play and responds to movement and jumping in the opening caverns. |
| 🟢 | Game Over (Dinamic original, side 1) | `.tzx` | Native ROM loading preserves the headerless records. Selecting Play enters the opening area in stock 48K and original 128K |
| 🟢 | Game Over (Dinamic original, side 2) | `.tzx` | Boots independently and accepts the World 2 access code. Selecting Play enters the forest in stock 48K and original 128K |
| 🟢 | Game Over (Imagine, sides 1 and 2) | `.tzx` | Both sides boot independently and enter gameplay by selecting Play on original 128K. Side 1 stops at a tape marker; side 2 reaches tape end |
| 🟢 | Game Over (Summit, sides 1 and 2) | `.tzx` | Side 1 enters the opening area; side 2 enters the forest after accepting the access code. Both checkpoints reproduced on stock 48K and original 128K |
| 🟢 | Garfield (original Alcatraz-protected release) | `.tzx` | Protected loading completes, ends the tape cleanly, and reaches the illustrated control-selection menu |
| 🟢 | Gauntlet (Kixx, sides 1 and 2) | `.tzx` | Verified stock 48K and original 128K. Keep side 1 mounted through setup and resume it at its stop marker when asked. At `REWIND TAPE TO START OF SIDE 2`, insert side 2, press Space and wait for `START THE TAPE` before pressing Play. The Warrior moves and scores in the opening dungeon; the first side-2 marker stops playback without consuming the next record |
| 🟢 | Gauntlet (U.S. Gold original, sides 1 and 2) | `.tzx` | Verified stock 48K and original 128K. Keep side 1 mounted through setup and let it resume when the game requests data. Swap only at the explicit side-2 prompt, then press Space and wait for `START THE TAPE` before pressing Play. The Warrior moves and scores in the opening dungeon; playback stops automatically before the next side-2 record |
| 🟢 | Ghostbusters (Activision, 128K) | `.tap` | On original 128K, the tape ends cleanly. Keyboard controls, franchise setup, vehicle and trap purchases, routing on the city map, and left/right steering on the road were verified. Stock 48K reaches franchise setup but displays corruption before vehicle selection with this 128K release (`Ghostbusters (1984)(Activision)(128K).tap`). |
| 🟢 | [Ghostbusters (Rafael Vico Costa, Spanish adventure)](https://worldofspectrum.net/item/0014372/) | `.tzx` | Standard Load Tape reaches headquarters in stock 48K and original 128K. Selecting the north exit leads to the city streets in both modes, with the tape stopped before the final `DAGA` header. This is a different game from the Activision release (`Ghostbusters.tzx`). |
| 🟢 | Golden Axe (Virgin original, tapes 1 and 2) | `.tzx` | In stock 48K and original 128K, finish character and control selection on Side 1. At `LOADING GAME PLEASE WAIT`, use **Change Tape** to insert Side 2 without resetting, then press Play. Stop the tape when the one-player/two-player menu appears, as directed by the [original instructions](https://www.manualzz.com/doc/25353169/sega-golden-axe-instructions). Starting one player reaches the first forest stage; movement and combat verified with the next tape record still unread. |
| 🟢 | Grange Hill (Argus Press 48K/128K and Bug-Byte sides 1/2) | `.tzx` | The original 48K tape and Bug-Byte Side 1 reach tape end and respond to the same dialogue, movement and Pick Up menu inputs in stock 48K without returning to BASIC. Bug-Byte Side 1 also works on original 128K. The original 128K tape and Bug-Byte Side 2 pass the same gameplay checks as fresh loads on original 128K. Side 2 is a standalone 128K edition, not a continuation: inserting and playing it during a Side 1 game does not load it. |
| 🟠 | Gremlins 2: The New Batch (English 128K TAP) | `.tap` | Original 128K reaches playable Level 1. Stock 48K reaches the menu but returns to the Sinclair screen after starting, on both the baseline and the current loader. |
| 🟢 | Gremlins 2: The New Batch (Elite) | `.tzx` | Stock 48K and original 128K reach Level 1 with responsive keyboard controls. Start the game, resume the tape once at the tape prompt, then press Fire when the level is ready. The deck stops at the next recorded marker before reading Level 2. |
| 🟢 | Gremlins: The Adventure | `.tzx` | Stock 48K and original 128K reach the bedroom. At the adventure prompt, enter `GO DOWN` to reach the living room and continue the game. |
| 🟢 | Gutz | `.tzx` | Tape reaches end in stock 48K and original 128K. Starting from the menu enters the first cavern, where keyboard input moves the player and scrolls the playfield. |
| 🟢 | Gryzor (128K tape) | `.tzx` | Original 128K loads the unmodified tape to the same control menu as Fuse with tape traps off. With Instant tape loading On and Off, Derby plays the opening jungle stage with transport stopped at the final marker; pressing Play again reaches tape end without interrupting gameplay (`Gryzor - 128k.tzx`) |
| 🟢 | Gryzor (48K tape) | `.tzx` | In stock 48K with Instant tape loading On and Off, the tape stops at the first marker. Dismiss `STOP THE TAPE / PRESS ANY KEY`, select keyboard and start. The opening jungle stage plays without advancing the tape; later records were not tested (`Gryzor - 48k.tzx`) |
| 🟢 | Head Over Heels | `.tap` | Loading reaches the complete illustrated title screen and remains stable |
| 🟢 | Glider Rider (Bug-Byte and Quicksilva original) | `.tzx` | The Bug-Byte release reaches its complete title screen in 48K mode; the Quicksilva 128K release completes native ROM pulse loading, reaches its control menu, accepts Kempston selection, and enters gameplay |
| 🟢 | Harrier Attack | `.tzx` | Standard loading completes and reaches the illustrated skill-selection screen |
| 🟢 | Halls of the Things (Clam case and MC box) | `.tzx` | In 48K and 128K, Load Tape issues the native `LOAD "" CODE` command and playback ends. Press Space to continue. The Clam Case edition reaches the maze; the MC Box edition reaches the in-game status screen |
| 🟢 | Headstart | `.tzx` | Select keyboard and start from the level selector. Stock 48K and original 128K enter timed Level 1 gameplay. |
| 🟢 | Heavy on the Magick (Gargoyle original) | `.tzx` | 128K loading reaches the same introductory advice screen as the snapshots |
| 🟢 | Heavy on the Magick (Rebound) | `.tzx` | Native loading ends the tape in 48K and 128K. Space advances to the menu showing Axil's stats |
| 🟢 | Herbert's Dummy Run | `.tzx` | 128K loading reaches the illustrated title and press-any-key prompt |
| 🟢 | How to Be a Complete Bastard (128K TAP and TZX) | `.tap`, `.tzx` | The TAP reaches tape end in original 128K. The TZX stops at the recorded marker in stock 48K. On both, `6` starts the house-party scene (`Bastard 128k.tap`, `How To Be A Complete Bastard.tzx`) |
| 🟢 | Hunchback | `.tzx` | 128K loading reaches the illustrated title. Space advances to the control menu |
| 🟢 | The Hunt for Red October | `.tzx` | Stock 48K reaches tape end and the live submarine simulation. The mission clock advances and the instrument panel changes during input (`The Hunt For Red October.tzx`) |
| 🟢 | The Ice Temple (Bubble Bus original) | `.tzx` | Stock 48K reaches tape end. Keyboard selection and `0` enter the temple with the character and fuel, mode and temperature HUD visible (`The Ice Temple (Bubble Bus, OR).tzx`) |
| 🟢 | Hybrid | `.tzx` | Normal Load Tape reaches tape end and the control menu in stock 48K and original 128K. Enter starts the opening room and keyboard input moves the droid in both modes. |
| 🟢 | Hydrofool (original and Rack-It) | `.tzx` | Both releases complete their mounted continuation, end the tape cleanly, and reach the control-selection menu |
| 🟢 | Ikari Warriors | `.tzx` | Both the original and Encore releases load and run; transport stops after loading |
| 🟢 | Impossible Mission | `.tap`, `.tzx` | The TAP plus primary, Bugfix, and Ricochet TZX releases complete protected loading and reach the control menu; protected chained BASIC stages retain exact ROM interpreter-cursor handling |
| 🟢 | Impossible Mission II | `.tzx` | US Gold original and both Kixx sides complete protected loading and reach stable game/control screens |
| 🟢 | Impossamole (Gremlin original, sides 1-2) | `.tzx` | Both 48K and 128K modes reach the control and level menus. Side 1 contains the main program and Klondike; Side 2 contains Orient, Iceland, Amazon, and the final level. At `START TAPE`, leave Side 1 mounted for Klondike. In original 128K, the saved pair survives a DERBY restart and switches both ways with the tape stopped. For Amazon, switch to Side 2, jump to the Amazon section or its bookmark, then press Play. Scrubbing into the Amazon leader and previewing it also leaves the tape stopped; manual Play reaches `PRESS FIRE` and stops at the next marker. Fire enters gameplay. On Linux, the saved pair survived restart; manual Side 2 playback of Orient reached gameplay and stopped before Amazon. The game does not identify the required side; the wrong record can produce `LOAD ERROR` |
| 🟢 | Indiana Jones and the Last Crusade (128K TAP and Kixx/US Gold TZX releases) | `.tap`, `.tzx` | The TAP initial load auto-stops at the picture and resumes into gameplay; in 48K mode both TZX releases reach title/options, request side 2, preserve live state across tape replacement, load The Cross of Coronado into gameplay, and stop at the next marker |
| 🟢 | Indiana Jones and the Temple of Doom (Kixx and US Gold original) | `.tzx` | Both releases reach the stop-tape prompt and advance to the complete quest-start screen; the US Gold release requires 48K mode |
| 🟢 | Into the Eagle's Nest (original release) | `.tzx` | Loading reaches the valuables/control screen and automatically stops transport at the completed handoff |
| 🟢 | Jack the Nipper (Kixx and original releases) | `.tzx` | Both releases reach their stable title/control screens |
| 🟢 | Jack the Nipper II: In Coconut Capers (Kixx and original releases) | `.tzx` | Both releases reach the title menu and enter gameplay in 48K and 128K. Kixx leaves the extra graphics records on the mounted tape, which ends automatically after they play through |
| 🟢 | Jack the Ripper (sides A and B) | `.tzx` | Both sides reach their distinct stable title/part screens |
| 🟢 | Jet Set Willy II (original and Ricochet releases) | `.tzx` | The Ricochet release reaches active gameplay; the original reaches its copy-protection code-entry screen after the expected ENTER prompt |
| 🟢 | Joe Blade | `.tzx` | Loading reaches the stable title/options screen |
| 🟢 | Joe Blade 2 (48K and 128K) | `.tzx` | Both editions reach their stable title/information menus |
| 🟢 | Joe Blade 3 (48K and 128K) | `.tzx` | Both editions reach their stable control-selection menus |
| 🟢 | Kick Off | `.tzx` | In stock 48K, the tape ends and the default one-player selection opens the pitch. Direction and Fire inputs work in practice (`Kick Off.tzx`) |
| 🟢 | Kick Off 2 | `.tzx` | Loading reaches its complete title/menu prompt and remains stable |
| 🟢 | Killed Until Dead (sides 1 and 2) | `.tzx` | In stock 48K and original 128K, press `Q` to leave joystick selection, define the keyboard controls, then confirm with `Y`. Press Play to continue past the recorded stop. Keep Side 1 inserted at **Insert mystery tape**; do not rewind or switch. If it is still playing, let it reach the next stop, then press Play again for the difficulty menu. Choose **Elementary, my dear Watson** and **Weight Watchers** with the defined Fire key. At the next **Press PLAY on tape**, use the arrow next to **Choose tape...** to switch to the paired Side 2, or choose the file and select **Change tape**. Press Play. The desk and Notes work, and the tape stops before the next data record |
| 🟢 | Knight Force | `.tzx` | In 48K and 128K, stop the tape at `PRESS STOP`, press a key and resume at `PRESS PLAY`. Stop again at the next prompt and press a key to enter the blue courtyard. The timer runs and the round reaches Game Over (`Knight Force.tzx`) |
| 🟢 | Knight Rider | `.tzx` | In 48K, the tape stops at its marker and reaches the mission menu. Choosing keyboard and starting reaches the in-game briefing and destination map |
| 🟢 | Kong | `.tzx` | In stock 48K, select Kempston with `2`, then `0` and Fire. Movement and jumping work on the first ladder screen (`Kong.tzx`) |
| 🟢 | Kong Strikes Back | `.tzx` | In stock 48K, `S` starts the fairground round. The clock counts down and the player moves along the track (`Kong Strikes Back.tzx`) |
| 🟢 | Kung-Fu Master (Americana and US Gold/Ocean original) | `.tzx` | Both releases reach their complete illustrated title screens; the original accepts input into its start/demonstration menu after its padded two-stage BASIC prefix and protected loader complete |
| 🟢 | Kwah! (Melbourne House original) | `.tzx` | In 48K mode, the ROM-driven continuation completes, ends the tape cleanly, accepts SPACE at the start prompt, and enters the game |
| 🟠 | Last Ninja 2 (System 3 original, sides 1/2) | `.tzx` | Side 1 stops at the recorded marker; park movement and combat work in stock 48K and original 128K. In a diagnostic that advanced the game's level-completion routine, the unmodified Street record was rejected before writing its payload in both modes. Shortening its first sync pulse in memory let the payload load in 128K; the tape file and emulator timing are unchanged. The original Side 2 loads the playable Basement and stops before the next record in both modes when inserted at the Basement prompt reached from Hit Squad Side 1. The same-release handoff remains unverified. |
| 🟠 | Last Ninja 2 (Hit Squad, sides 1/2) | `.tzx` | Side 1 stops at the recorded marker; park movement and combat work in stock 48K and original 128K. Advancing the game's level-completion routines in a diagnostic let the normal loader read the Street and Sewers records and reach `PLEASE INSERT SIDE B`. Changing to Hit Squad Side 2, pressing Space and playing the tape loads the playable Basement in both modes. The tape stops at the marker before the next record. An uninterrupted playthrough to the prompt was not verified. |
| 🟠 | Lotus Esprit Turbo Challenge (Gremlin sides 1/2) | `.tzx` | Side 1 reaches tape end in stock 48K and original 128K. Starting via the options and race briefings reaches the first race, where speed advances and steering responds. Side 2 was mounted separately; the handoff remains unverified. |
| 🟢 | Lunar Jetman (Ultimate) | `.tap`, `.tzx` | Both tape formats reach the stable game-selection menu |
| 🟢 | Magician | `.tap` | Loading reaches the illustrated adventure opening and remains stable |
| 🟢 | Manic Miner | `.tzx` | Standard header/data loading completes in 48K mode and reaches the stable animated game/attract screen |
| 🟢 | Marauder | `.tzx` | Tape reaches end in stock 48K and original 128K. Starting from the title enters the first stage; steering moves the battlecar across the scrolling playfield. |
| 🟠 | Marble Madness Deluxe Edition (both sides) | `.tzx` | Side 1 reaches tape end in stock 48K and original 128K. Both start the first course and respond to steering. Side 2 was mounted separately; the handoff remains unverified. |
| 🟢 | Mario Bros (Hit Squad and Ocean original) | `.tzx` | Both editions reach the first pipe-platform stage after selecting one player, in stock 48K and original 128K. The Ocean tape ends and the Hit Squad tape stops at the handoff. The Ocean original also cleared Phase 1 in stock 48K using the default movement and jump keys (`Mario Bros (Hit Squad (_)).tzx`, `Mario Bros (Ocean, OR).tzx`) |
| 🟢 | Marsport | `.tzx` | Ends in both modes and the entry option opens the first corridor with responsive keyboard actions (`Marsport.tzx`) |
| 🟢 | MASK II (Gremlin original) | `.tzx` | In 48K and 128K, the tape stops at its explicit marker and the controls menu accepts input into the mission briefings. Mission gameplay was not checked (`Mask II (Gremlin, OR).tzx`) |
| 🟢 | Match Day II (original and Hit Squad releases) | `.tzx` | Both releases reach their stable joystick-selection menus |
| 🟢 | Micronaut One | `.tzx` | The tape reaches end in stock 48K and original 128K. Both start Level 1 from the Play and View menus, and the ship responds to flight controls in the Tunnels of Ceres. |
| 🟢 | Mikie (Hit Squad) | `.tzx` | Tape reaches End and Interface II movement works in the first classroom in stock 48K and original 128K (`Mikie (Hit Squad).tzx`) |
| 🟢 | Mikie (Imagine original) | `.tzx` | Tape reaches End and Interface II movement works in the first classroom in stock 48K and original 128K. On 128K, the loader starts in 48 BASIC without changing 128K timing or paging (`Mikie (Imagine, OR).tzx`) |
| 🟢 | Milk Race (Mastertronic original) | `.tzx` | Ends in both modes. Keyboard input advances past the route map into the timed cyclist race (`Milk Race (Mastertronic, OR).tzx`) |
| 🟢 | Moon Magic | `.tap` | In stock 48K and original 128K, entering `NORTH` from the starship prompt moves to the transport computer room and opens the next command prompt. |
| 🟢 | Moon Strike (Mirrorsoft MovieLoad) | `.tzx` | Stock 48K and original 128K reach tape end. Enter advances from the loading picture; the opening stage scrolls and the ship responds to controls in both modes. |
| 🟢 | Movie | `.tzx` | Tape ends in stock 48K. The intro advances into the opening isometric room with the player and action HUD (`Movie.tzx`) |
| 🟢 | Mugsy | `.tzx` | Both recordings end in stock 48K and advance through the interactive comic to the financial report. Revenge Side B is the original Mugsy, included as a bonus (`Mugsy.tzx`, `Mugsy's Revenge - Side B.tzx`) |
| 🟢 | Mugsy's Revenge (Side A) | `.tzx` | Tape ends in stock 48K. Declining joystick input advances through the opening contract to the in-game command box (`Mugsy's Revenge - Side A.tzx`) |
| 🟢 | Nebulus (Hewson slow-load release) | `.tzx` | Loading completes, ends the tape cleanly, and reaches the stable title/high-score screen |
| 🟢 | NARC (Ocean, 128K program and levels) | `.tzx` | Insert side B when requested and press Play. The tape stops automatically at the intro and both first-mission Space prompts. Select `D` for one player and resume when the game says `START TAPE`. The Junkyard reaches gameplay with no rewind or seek |
| 🟢 | Navy Moves (Dinamic Serie Leyenda English and Hit Squad, both parts) | `.tzx` | In 128K, both Part 1 editions reach the control menu, and both Part 2 editions accept a key and reach the access-code prompt. Code entry and gameplay were not checked |
| 🟢 | Navy SEALs (Ocean, 128K, sides A and B) | `.tzx` | Side A loads Mission 1 (The Harbour); side B loads Mission 2 (The Streets of Beirut). Both reach gameplay in 128K and end the tape. The two missions load independently: use Load Tape for side B, not Insert Tape and resume. There is no live handoff or following stage record to preserve |
| 🟢 | Nifty Lifty (Currys) | `.tzx` | In both 48K and 128K, the native ROM starts at the next BASIC line after the saved autorun line number. Selecting a speed starts Level 1 |
| 🟢 | The Fall Guy (Elite original, sides 1 and 2) | `.tzx` | Both sides load the same game independently in stock 48K with Instant tape loading On and Off. No side swap is needed. Each reaches tape end and enters the opening train stunt, where running and jumping work. Side 2 uses a faster recorded loader; Side 1 needs the native ROM load even when Instant tape loading is enabled (`Fall Guy (orig.) Side 1.tzx`, `Fall Guy (orig.) Side 2.tzx`) |
| 🟢 | The Muncher (Gremlin) | `.tzx` | This [128K release](https://explorer.specnext.dev/zxdb/releases/3323/0) reaches tape end and playable seashore movement in original 128K with Instant tape loading On and Off. Cycle the controls to Keyboard, then press Space to select it. `H` pauses and Space resumes play. Stock 48K reaches tape end but stays on the Chewits loading artwork (`The Muncher.tzx`) |
| 🟢 | The Incredible Shrinking Fireman (Mastertronic) | `.tzx` | Stock 48K and original 128K reach the control menu. Choose keyboard with `2`, then press `S` to start; input changes the player position in the opening room. |
| 🟢 | The Ninja Warriors (Dro Soft, side A) | `.tzx` | Cold-boots at normal tape speed and enters gameplay in both 48K and original 128K. In 128K, side A ends automatically |
| 🟢 | The Ninja Warriors (Dro Soft, side B) | `.tzx` | On original 128K, complete Mission 1 from side A, then insert side B and press Play at `PRESS PLAY ON TAPE`. Mission 2 loads as part of the same session without `DATA ERROR`. Manually stop at `PRESS FIRE TO PLAY` to leave the next data record unread, then press Fire to continue. Verified with keyboard input only, without restoring a snapshot or skipping a mission |
| 🟠 | The Ninja Warriors (TAP edition) | `.tap` | Cold-boots and enters gameplay in 48K. On original 128K, starting a game from the controls menu leads to a black or corrupt display. A second emulator reproduces the failure with continuous tape playback. Use the Dro Soft TZX for original 128K (`NINJAWAR.TAP`) |
| 🟠 | The Ninja Warriors (Tronix, sides 1 and 2) | `.tzx` | Side 1 reaches gameplay in 48K. On +2A, cold-boot unmodified side 1 and complete Mission 1. At `PRESS PLAY ON TAPE`, insert unmodified side 2 and press Play. Stop at `PRESS FIRE TO PLAY` to leave the next record unread, then press Fire to play Mission 2. Verified in one session using keyboard input and tape controls, without debugger assistance or snapshots. Unmodified side 1 still stalls at the copyright notice on original 128K. A separate timing-adjusted copy with 10.9% longer protected pulses starts gameplay on original 128K and reaches Mission 4 gameplay from unmodified side 2 after a debugger-assisted advance |
| 🟠 | The Ninja Warriors (Virgin, Speedlock 4 and 7) | `.tzx` | Both editions enter gameplay in 48K but stall at the copyright notice on an original 128K cold boot. In 48K, cold-boot unmodified Speedlock 7 side A and complete Mission 1. At `PRESS PLAY ON TAPE`, insert unmodified side B and press Play. Stop at `PRESS FIRE TO PLAY`, then press Fire to play Mission 2 without consuming the next record. Verified in one session with two-player controls, without a debugger or snapshots. Separately, original 128K loads and plays Mission 4 from Speedlock 7 side B when starting from a saved checkpoint (`The Ninja Warriors.tzx`, `Ninja Warriors - Side A.tzx`, `Ninja Warriors - Side B.tzx`) |
| 🟢 | North Star (Gremlin) | `.tzx` | Native loading reads the headerless continuation and ends the tape. The control menu and opening gameplay work in 48K and 128K (`Northstar (Gremlin).tzx`) |
| 🟢 | Nosferatu the Vampyre (Piranha) | `.tzx` | 128K loading reaches the main menu |
| 🟢 | OutRun | `.tap` | Native ROM loading automatically stops at the complete loading picture with the first unclaimed level record preserved; a key reaches the game mode menu, selecting OutRun automatically resumes and loads Stage 1, then transport stops again at the untouched next-level record while gameplay continues |
| 🟢 | Pac-Land | `.tzx` | In 48K mode, ROM-driven loading reaches the game/high-score screen and remains stable |
| 🟢 | Paperboy (Elite original and Encore) | `.tzx` | Both releases reach the high-score/start screen and remain stable; Encore completes protected playback and ends the tape cleanly from both 48K and 128K startup selections |
| 🟢 | Paperboy 2 (Mindscape) | `.tzx` | Loading reaches the character-selection menu and remains stable |
| 🟢 | Para Academy (Zeppelin) | `.tzx` | Stock 48K reaches tape end and starts the timed parachute event with Instant On and Off (`Para Academy (Zeppelin).tzx`) |
| 🟢 | Pasteman Pat (Silverbird original) | `.tzx` | Normal Load Tape preserves the order of the code and overlapping picture records. The tape ends and the timed BillBoard game starts in stock 48K and original 128K (`Pasteman Pat (Silverbird, OR).tzx`) |
| 🟢 | Phantom Club (Ocean original) | `.tzx` | Stock 48K and original 128K reach tape end with Instant On and Off. Select `2` for Kempston and press Fire. Movement and firing work in the opening room. Fuse also reaches the control menu with traps off in both models (`Phantom Club (Ocean, OR).tzx`, 64,527 bytes, SHA-256 prefix `23C58D30D790`) |
| 🟢 | Pietro Bros. v1.91 (stop slip sliding fix) | `.tap` | The hybrid BASIC bootstrap and mounted remainder reach tape end in 48K and 128K. Starting a one-player game reaches active Phase 1 in both modes |
| 🟠 | Ping Pong (Imagine original) | `.tzx` | Stock 48K stops at the load handoff with Instant On and Off. Player and control selection work and the court appears at the level selector; a rally was not verified (`Ping Pong (Imagine, OR).tzx`) |
| 🟠 | Pink Panther (Gremlin original) | `.tzx` | Stock 48K reaches tape end with Instant On and Off. The title asks for Up or 0; the tested inputs did not enter a stage (`Pink Panther (Gremlin, OR).tzx`) |
| 🟠 | Pixel Quest | `.tap` | Stock 48K reaches tape end and the title/control prompts with Instant On and Off. With Instant Off it advances to the Practice selection; first-stage gameplay remains unverified (`Pixel Quest.tap`) |
| 🟢 | Platoon (Hit Squad and Ocean original, 48K) | `.tzx` | Both stop at the opening marker in stock 48K. One manual Play after setup loads the first jungle stage and stops at the next marker. Verified gameplay and scoring; the Ocean original was retested with Instant tape loading On and Off (`Platoon (Hit Squad).tzx`, `Platoon 48K (Ocean, OR) s1.tzx`) |
| 🟠 | Platoon (Ocean original, 48K side 2) | `.tzx` | With Instant tape loading On and Off, load Side 1's common data in stock 48K. At the first `ENTERING THE COMBAT ZONE` screen, insert Side 2 without resetting and press `F5`. The jungle loads, the tape stops at its recorded marker, and movement and scoring work. This verifies the first section from Side 2, not the [documented restart after losing a later section](https://www.gamesdatabase.org/Media/SYSTEM/Sinclair_ZX_Spectrum/manual/Formated/Platoon_-_1988_-_Ocean_Software_Ltd..pdf#page=2) (`Platoon 48K (Ocean, OR) s2.tzx`) |
| 🟢 | Platoon (Ocean original, 128K) | `.tzx` | Tape ends in original 128K. Cursor controls start the first jungle stage and reach the soldier selection after a scored encounter (`Platoon 128K (Ocean, OR_) s1.tzx`) |
| 🟢 | Play It Again Sam (MAD original) | `.tzx` | In stock 48K and original 128K, Part 1 stops at the recorded marker with Part 2 unread. At `Please Start the tape`, press Play once without changing tapes. The tape ends, the code word from Part 1 is accepted, and `ENTER BUILDING` then `UP` reach the first landing in Part 2 (`Play It Again Sam (MAD, OR).tzx`) |
| 🟢 | Quazatron (Hewson original) | `.tzx` | Tape ends in stock 48K. Keyboard controls start the game and move the droid in the opening isometric city (`Quazatron (Hewson, OR).tzx`) |
| 🟢 | Rambo (Hit Squad) | `.tzx` | Long protected loader completes; title and game screens run |
| 🟢 | Rambo (Ocean) | `.tzx` | Speedlock BASIC handoff uses real-ROM bootstrap; protected pulse loading completes without initial screen corruption |
| 🟢 | Ramparts (Go! original) | `.tzx` | Stock 48K and original 128K with Instant On and Off: the tape ends, and `S`, `1`, `K` then Kempston Fire starts one-player combat. Movement and sword attacks work. Fuse 1.10.1 also reaches the title with traps on and off in both models ([World of Spectrum](https://worldofspectrum.net/item/0004020/), `Ramparts (Go!, OR).tzx`) |
| 🟢 | Ramparts (Erbe and IBSA reissues) | `.tzx` | Both reach tape end in stock 48K and original 128K with Instant On and Off. Select one player and Kempston with `S`, `1`, `K` and Fire. Movement and sword attacks work in the opening fight. Fuse 1.10.1 reaches the title for both with traps on and off in both models ([World of Spectrum](https://worldofspectrum.net/item/0004020/), `Ramparts (Erbe).tzx`, `Ramparts (Erbe - Serie Leyenda).tzx`) |
| 🟢 | Rapid Fire (Mastertronic original) | `.tzx` | Stock 48K reaches tape end and enters Level 1 with Instant On and Off (`Rapid Fire (Mastertronic, OR)).tzx`) |
| 🟢 | Rasputin (Firebird Softlock, 48K) | `.tzx` | Stock 48K reaches tape end and opens the isometric playfield with Instant On and Off (`Rasputin 48K (Firebird, Softlock).tzx`) |
| 🟢 | Rastan (Hit Squad, 128K) | `.tzx` | Original 128K stops after the first part with Instant On and Off. With Instant Off, acknowledge the prompt, press Play once and choose controls to enter Round 1. The filename says 1288K (`Rastan (Hit Squad) 1288K.tzx`) |
| 🟢 | Rastan (Hit Squad, 48K) | `.tzx` | Stock 48K stops at the first recorded marker and enters Round 1 from its controls with Instant On and Off. Later record handoffs were not checked (`Rastan (Hit Squad) 48K.tzx`) |
| 🟢 | Rastan (Imagine original, 128K) | `.tzx` | Original 128K stops after the first part with Instant On and Off. With Instant Off, acknowledge the prompt, press Play once and choose controls to enter Round 1 (`Rastan (Imagine, OR) 128K.tzx`) |
| 🟢 | Rastan (Imagine original, 48K) | `.tzx` | Stock 48K stops at the first recorded marker and enters Round 1 from its controls with Instant On and Off. Later record handoffs were not checked (`Rastan (Imagine, OR) 48K.tzx`) |
| 🟢 | Red Hawk (parts 1 and 2) | `.tap` | In 48K, both headered multi-stage CODE chains reach their distinct start screens and the tapes end cleanly. In original 128K, neither reached the same start screen |
| 🟢 | Rentakill Rita (Mastertronic original) | `.tzx` | Stock 48K reaches tape end and opens the first isometric room with Instant On and Off (`Rentakill Rita (Mastertronic, OR).tzx`) |
| 🟢 | Rick Dangerous (Kixx) | `.tzx` | Protected loading reaches the control-selection menu and remains stable |
| 🟢 | Rider (Virgin original) | `.tzx` | Stock 48K and original 128K, Instant On and Off: Load Tape stops at the recorder prompt. Leave the tape stopped and press Space through the briefing and both instruction screens. Press F5 only at **Press Play**. The tape ends at the rank menu. Choose rank and player count with `1` twice, then press Space. Verified left and right parachute steering with `1` and `2` in the opening drop (`Rider (Virgin, OR).tzx`) |
| 🟢 | Road Blasters (Kixx, 128K) | `.tzx` | Original 128K reaches tape end with Instant On and Off. Space starts the road stage; acceleration and steering work (`Road Blasters (Kixx) 128K.tzx`) |
| 🟢 | Road Blasters (Kixx, 48K) | `.tzx` | Stock 48K loads Rally 1 with Instant On and Off. Space at the play prompt starts the road stage; acceleration and steering work (`Road Blasters (Kixx) 48K.tzx`) |
| 🟠 | Road Runner and Wile E. Coyote (Hi-Tec original) | `.tzx` | Stock 48K stops at the marker and reaches control setup with Instant On and Off. Play beyond setup remains unverified (`Road Runner And Wile E. Coyote (Hi-Tec, OR).tzx`) |
| 🟠 | Road Runner (Kixx, Side 1) | `.tzx` | Stock 48K reaches tape end and accepts control/start input with Instant On and Off. Level 1 gameplay was not confirmed (`Road Runner (Kixx) s1.tzx`) |
| 🟠 | Road Runner (Kixx, Side 2) | `.tzx` | Stock 48K continuation side was checked for playback with Instant On and Off; a same-session handoff from Side 1 was not reached (`Road Runner (Kixx) s2.tzx`) |
| 🟠 | Road Runner (US Gold original, Side 1) | `.tzx` | Stock 48K reaches tape end and accepts control/start input with Instant On and Off. Level 1 gameplay was not confirmed (`Road Runner (US Gold, OR) s1.tzx`) |
| 🟠 | Road Runner (US Gold original, Side 2) | `.tzx` | Stock 48K continuation side was checked for playback with Instant On and Off; a same-session handoff from Side 1 was not reached (`Road Runner (US Gold, OR) s2.tzx`) |
| 🟢 | Robocop 2 (Ocean original) | `.tzx` | Protected loading reaches the title screen and remains stable |
| 🟢 | Robocop 3 (Ocean original, SpeedLock 7) | `.tzx` | Protected loading reaches active gameplay and remains stable |
| 🟢 | The Rocky Horror Show (CRL original and Alternative, 128K) | `.tzx` | Both tapes reach playable mansion movement in original 128K with Instant tape loading On and Off. At the Time Warp start prompt, press Enter, choose Brad or Janet, then confirm keyboard controls with Enter. The Alternative tape runs to end; the CRL tape auto-stops near the end of its final record and plays without resuming. Playing out that tail reaches tape end without interrupting gameplay (`The Rocky Horror Show (CRL, OR) 128k.tzx`, `The Rocky Horror Show (Alternative) 128K.tzx`) |
| 🟠 | The Rocky Horror Show (CRL original and Alternative, 48K) | `.tzx` | Both stock 48K tapes reach the animated Time Warp title and the Brad/Janet selector. Mansion gameplay was not confirmed (`The Rocky Horror Show (CRL, OR) 48k.tzx`, `The Rocky Horror Show (Alternative) 48K.tzx`) |
| 🟢 | Roller Coaster (Elite) | `.tzx` | End-of-load transition starts the game correctly |
| 🟢 | Rotozlow | `.tap` | Loading reaches the demo-generation sequence and continues executing without an error |
| 🟢 | Scuba Dive (Durell) | `.tzx` | Nonstandard leading tape structure mounts and loads correctly |
| 🟢 | Shao Lin's Road (Hit Squad and The Edge original) | `.tzx` | Tape ends in both modes. Select keyboard with `1`, then `5` to start. Opening arena gameplay checked on Hit Squad in stock 48K and The Edge original in original 128K (`Shao Lin's Road (Hit Squad).tzx`, `Shao Lin's Road (The Edge, OR).tzx`) |
| 🟢 | Sherlock (Melbourne House original and v2.0) | `.tzx` | Both load into the opening sitting room in stock 48K and original 128K. `LOOK` redraws the room and `NORTH` returns the same blocked-movement response as the snapshots. The original stops after the final record; v2.0 reaches End (`Sherlock (Melbourne House, OR).tzx`, `Sherlock (Melbourne House) v2.0.tzx`) |
| 🟢 | Shinobi (Mastertronic Plus and Tronix, first sides) | `.tzx` | Both releases stop after loading Mission One with instant loading on and off. Press Space at the title, then `3` to begin. In stock 48K, **Press Fire to Play** means `M`, not tape Play. Original 128K enters the street directly. Movement and combat work in both modes with the tape stopped. Leave the first side in place for Mission Two (`Shinobi (Mastertronic Plus) s1.tzx`, `Shinobi (Tronix) Side A.tzx`) |
| 🟠 | Shinobi (Mastertronic Plus and Tronix, second sides) | `.tzx` | Both sides start with Mission Three data. Changing tapes without resetting in 48K and 128K preserves Mission One gameplay and leaves the replacement stopped at the beginning. Loading Mission Three at the actual side change is still unverified (`Shinobi (Mastertronic Plus) s2.tzx`, `Shinobi (Tronix) Side B.tzx`) |
| 🟢 | Silent Service (Microprose original) | `.tzx` | Stock 48K reaches tape end. Torpedo practice accepts half speed, full speed and stop orders. Speed changes on the instrument display (`Silent Service (Microprose, OR).tzx`) |
| 🟢 | Silk Worm (Mastertronic Plus and Virgin original) | `.tzx` | In stock 48K, `4` selects Kempston and `0` starts Wave 1. The helicopter moves and fires on both releases. Mastertronic stops before the trailing pause; Virgin reaches End (`Silk Worm (Mastertronic Plus).tzx`, `Silk Worm (Virgin, OR).tzx`) |
| 🟠 | Sirwood (Opera original, Spanish, side 1) | `.tzx` | Stock 48K reaches the animated intro. Playing the tape straight through leaves the intro running at End. Starting Part I from tape remains unverified (`Sirwood (Opera, OR, Spanish) s1.tzx`) |
| 🟠 | Sirwood (Opera original, Spanish, side 2) | `.tzx` | This is the +2A version, not a continuation of side 1. Stock 48K and original 128K show the compatibility notice. The +2A runs the animated intro, but gameplay from tape is unconfirmed (`Sirwood (Opera, OR, Spanish) s2.tzx`) |
| 🟢 | Skool Daze (Microsphere original) | `.tzx` | Native ROM loading completes, ends the tape cleanly, and reaches the active demonstration screen |
| 🟢 | Space Harrier (Elite original and Encore) | `.tzx` | Both releases reach the start/control menu and remain stable |
| 🟢 | Spy Hunter (original, Erbe, Erbe Serie Leyenda, Kixx, and TAP) | `.tap`, `.tzx` | In 48K, all five copies end the tape cleanly. The original `Spy Hunter.tzx` and `SPYHUNTE.TAP` accept custom keys and reach Novice road gameplay, with driving and scoring verified without pokes. The Erbe, Erbe Serie Leyenda, and Kixx copies were checked to the title or control menu only |
| 🟢 | Spy vs. Spy (Beyond original and Hi-Tec) | `.tzx` | Both tapes end in 48K and reach the animated split-screen demonstration |
| 🟢 | Spy vs. Spy II: The Island Caper (Databyte original and Hi-Tec, both sides) | `.tzx` | All four images load independently in 48K and reach the split-screen demonstration. The Hi-Tec side 2 copy also accepts player selection and reaches the Player 1 controls menu |
| 🟢 | Star Farce (Mastertronic original) | `.tzx` | In 48K, loading ends cleanly and reaches the credits and press-any-key prompt |
| 🟢 | Star Firebirds (Firebird) | `.tzx` | Stock 48K reaches tape end with Instant On and Off and starts the one-player shooting stage with Instant On (`Star Firebirds (Firebird).tzx`) |
| 🟢 | Star Paws (Software Projects original and Alternative) | `.tzx` | Both reach the animated title in 48K. The original automatically pauses at the handoff; the Alternative tape reaches end |
| 🟢 | Star Trek (Mikro-Gen original) | `.tzx` | Loads through the native 48 BASIC tape path, stops tape playback automatically, and enters gameplay in both 48K and 128K |
| 🟢 | Star Wars (Hit Squad) | `.tzx` | Loading reaches the complete X-Wing control menu and remains stable |
| 🟢 | Star Wars (Domark original, sides 1 and 2) | `.tzx` | The explicit stop/key/resume sequence reaches the complete title screen from both sides; side 2 requires 48K mode |
| 🟢 | Starbike (The Edge) | `.tzx` | Stock 48K and original 128K reach tape end and playable one-player flight. With keyboard controls, `Q` confirms the control, sound and speech options; `A` highlights One Player and `Q` starts it. Thrust, steering in both directions and combat scoring work with the tape ended (`Starbike (Edge).tzx`) |
| 🟢 | Starglider (48K original) | `.tzx` | Loading reaches the in-game control menu and automatically stops at the handoff boundary |
| 🟢 | Starglider (Rainbird original releases 1 and 2, 128K) | `.tzx` | Both releases reach the complete Starglider title screen; release 1 automatically stops at its final handoff with one trailing signal block retained, while release 2 loads through native 128 BASIC and ends cleanly |
| 🟢 | Starglider 2 (48K original) | `.tzx` | Loading reaches the complete title screen and ends cleanly |
| 🟢 | Starglider 2 (Rainbird original, 128K) | `.tzx` | Hybrid protected loading preserves the 128K paging mirror, reaches the complete illustrated title screen, and ends cleanly |
| 🟢 | Starquake (Bubblebus original and Ricochet) | `.sna`, `.tzx` | The repaired standard-size 48K SNA and both TZX releases reach the control menu and remain stable |
| 🟢 | Starstrike II (Realtime original) | `.tzx` | The tape ends cleanly in 48K and original 128K. Verified a new game through star-system and target selection into combat, with responsive steering and laser fire in both modes |
| 🟢 | Steve Davis Snooker (CDS original and Blue Ribbon) | `.tzx` | Both reach the control menu and end the tape in 48K. Blue Ribbon also reaches the same menu in original 128K |
| 🟢 | Stop the Express (Sinclair original) | `.tzx` | Normal Load Tape uses native ROM playback because the BASIC loader's CODE block crosses its relocated stack. The tape ends cleanly in 48K and original 128K at the same train demo and control prompt as the snapshots. Press `K` to start Stage 1 with keyboard controls; movement was verified in both modes |
| 🟠 | Stormbringer (MAD original, 48K) | `.tzx` | Stock 48K reaches tape end and holds the controls menu with Instant On and Off; gameplay remains unverified (`Stormbringer 48K (MAD, OR).tzx`) |
| 🟢 | Stormlord (Hewson original) | `.tzx` | In 48K, the tape ends cleanly at the illustrated controls and start screen |
| 🟢 | Stormlord II: Deliverance (Hewson original) | `.tzx` | Part I reaches gameplay in stock 48K after one resume at the initial marker. Parts II and III reach gameplay with responsive keyboard movement in stock 48K and original 128K. Select the part at the initial stop, go to its named Level 2 or Level 3 section in Tape Transport, and press Play. At the score-code prompt, enter `RSJAREVA` for Part II or `RJOAAEVB` for Part III, then start from the game menu. Part II stops at the recorded marker with Part III unread; Part III reaches tape end. Neither restarts playback during gameplay |
| 🟢 | Strange Loop (Virgin original, Bug-Byte, and TAP) | `.tap`, `.tzx` | Both TZXs end cleanly in 48K at the start and control options. `STRANGEL.TAP` automatically pauses at the illustrated title; Space then `0` reaches the first room |
| 🟠 | Streaker (Bulldog original) | `.tzx` | Stock 48K reaches tape end and accepts input at its title and controls with Instant On and Off. Play beyond setup was not confirmed (`Streaker (Bulldog, OR).tzx`) |
| 🟢 | Street Hawk (Crash Subscribers Edition) | `.tzx` | In 48K, loading ends at the high-score and control-selection screen |
| 🟢 | Street Hawk (Ocean original) | `.tzx` | Stock 48K reaches tape end with Instant On and Off; Instant Off reaches active street gameplay with traffic (`Street Hawk (Ocean, OR).tzx`) |
| 🟢 | Stunt Bike Simulator (Silverbird original) | `.tzx` | Native ROM loading completes the protected handoff and ends the tape in 48K and original 128K. Press `N` at the title to start the playable Hang-glider Drop event |
| 🟢 | Subsunk (Firebird original) | `.tzx` | Stock 48K reaches tape end. Enter dismisses the introduction and opens the wardroom at the interactive text prompt (`Subsunk (Firebird, OR).tzx`) |
| 🟢 | Stunt Car Racer (Kixx and Micro Style, 48K and 128K) | `.tzx` | The four tapes end cleanly and reach the title in their named modes. Space opens key selection on both Micro Style editions |
| 🟢 | Super Cars (GBH, side 1 and side 2) | `.tzx` | The sides boot independently: side 1 is the 128K edition and reaches the sales office after Fire. Side 2 is the 48K edition; acknowledge the stop prompt and manually resume at `LOADING TRACK 1` to reach the first race. Later track loads were not checked |
| 🟠 | Super Soccer (Imagine original) | `.tzx` | Stock 48K reaches tape end and advances through the animated intro with Instant On and Off. A match was not confirmed from this tape (`Super Soccer (Imagine, OR).tzx`) |
| 🟠 | Super Stock Car (Mastertronic Plus original) | `.tzx` | Stock 48K reaches tape end and accepts input through car selection with Instant On and Off. A race was not confirmed (`Super Stock Car (Mastertronic Plus, OR).tzx`) |
| 🟠 | Super Ted (Longman original) | `.tzx` | Stock 48K reaches tape end and the joystick question with Instant On and Off. Activity beyond that prompt was not confirmed (`Super Ted (Longman, OR).tzx`) |
| 🟢 | Superman: The Game (Firebird original) | `.tzx` | Normal Load Tape uses native ROM playback, shows the loading artwork, and ends cleanly in 48K and original 128K. Press `8` at the options menu to start; player movement in Metropolis was verified in both modes |
| 🟢 | Superman: The Man of Steel (Tynesoft original) | `.tzx` | Verified first-stage flight and firing in 48K and original 128K. The tape stops at the control menu, resumes automatically when the game starts loading the first stage, and stops again with the next record unread |
| 🟢 | Target Renegade | `.tzx` | Both modes reach playable Level 1. In 48K, the tape stops once Level 1 is loaded. A gameplay-only level advance reaches `LOOKING FOR BLOCK 2` without moving the tape. One manual resume loads playable Level 2 and stops in the gap before the Level 3 header. In 128K, the complete game loads and transport reports tape end. Both modes remain responsive with good audio |
| 🟢 | The Goonies | `.tzx` | Loading reaches active gameplay and remains stable |
| 🟢 | The Great Escape (Ocean original) | `.tap`, `.tzx` | Both tape formats reach the control-selection menu and remain stable |
| 🟢 | The Growing Pains of Adrian Mole (Ricochet) | `.tzx` | Loading reaches the illustrated opening story screen and remains stable |
| 🟢 | The New Zealand Story (Hit Squad) | `.tzx` | On the original 128K, native ROM loading reaches the menu. Starting the game automatically resumes the tape and loads the first group of levels. The 1-1 to 1-2 transition plays from RAM with the tape cursor unchanged. The next actual tape request resumes automatically and loads the next group. At both stops the following record's pilot is still unread. Level transitions were exercised with the game's built-in level skip |
| 🟢 | The Oracle's Cave (Doric Computer) | `.tzx` | ROM-driven multi-stage loading completes; maze generation and level selection lead into the playable cave |
| 🟢 | Terrormolinos (Melbourne House original) | `.tzx` | Ends in both modes. A key advances past the introduction to the hallway, where the adventure accepts command input (`Terrormolinos (Melbourne House, OR).tzx`) |
| 🟢 | Three Weeks in Paradise (Mikro-Gen original, 48K) | `.tzx` | Stock 48K reaches tape end with Instant On and Off; game start into the jungle was verified with Instant Off (`Three Weeks In Paradise 48K (Mikro-Gen, OR).tzx`) |
| 🟢 | Through the Trapdoor (Alternative and Piranha original) | `.tzx` | Both editions end in 48K and original 128K. `S` opens the first room and keyboard controls change the scene (`Through The Trap Door (Alternative).tzx`, `Through The Trapdoor (Piranha, OR).tzx`) |
| 🟢 | Thrust (Firebird original) | `.tzx` | Ends cleanly in both modes. Starting with the defined keys reaches the flight HUD and the high-score screen after a run (`Thrust (Firebird, OR).tzx`) |
| 🟠 | Thrust II (Firebird original) | `.tzx` | Stock 48K reaches tape end and playable flight: `1` starts the game, `P` thrusts, and `Q` turns the ship. In original 128K, normal Load Tape stays at `Searching 00` after tape end. An aligned-pilot diagnostic and Fuse both got as far as the title artwork, but neither confirmed flight. Use stock 48K for this tape; original 128K is parked (`Thrust II (Firebird, OR).tzx`) |
| 🟢 | Thunder Blade (Erbe, sides 1 and 2) | `.tzx` | Side 1 ends at the side 2 prompt in 48K and original 128K. Replacing the tape without resetting and pressing Play reaches first-stage flight and stops at a side 2 marker (`Thunder Blade (Erbe, MC, 1988) s1.tzx`, `Thunder Blade (Erbe, MC, 1988) s2.tzx`) |
| 🟢 | Thunder Blade (Kixx) | `.tzx` | The combined tape reaches first-stage flight after a longer run and keyboard selection in 48K and original 128K. Later stage handoffs not checked (`Thunder Blade (Kixx).tzx`) |
| 🟢 | Thunder Blade (US Gold original, sides 1 and 2) | `.tzx` | Side 1 ends at the side 2 prompt in both modes. A stopped swap and Play reach first-stage flight; side 2 stops at a record marker (`Thunder Blade (US Gold, OR) s1.tzx`, `Thunder Blade (US Gold, OR) s2.tzx`) |
| 🟢 | Thunderbirds (Grandslam original, parts 1–4) | `.tzx` | All four tapes reach End and start their timed missions in stock 48K and original 128K. Parts 2–4 accept their mission passwords; equipment selection, movement and character switching work in each part (`Thunderbirds (Granslam, OR) Part 1.tzx`, `Thunderbirds (Granslam, OR) Part 2.tzx`, `Thunderbirds (Granslam, OR) Part 3.tzx`, `Thunderbirds (Granslam, OR) Part 4.tzx`) |
| 🟢 | Thundercats (Elite original, 128K tape) | `.tzx` | In original 128K, the tape runs to end without a manual resume. Kempston fire starts the game and Level 1 responds to movement, jumping and sword attacks (`Thundercats (Elite, OR) 128k.tzx`) |
| 🟢 | Thundercats (Elite original, 48K tape) | `.tzx` | Stock 48K stops at the first recorded marker and enters Level 1 with responsive keyboard movement and sword attacks; no resume is needed for the first level. In original 128K, press Play at each of the three recorded stops to finish loading. The tape ends and Level 1 plays with Kempston. Later 48K level loads were not checked (`Thundercats (Elite, OR) 48k.tzx`) |
| 🟢 | Thundercats (Encore) | `.tzx` | Stock 48K reaches Level 1 with responsive keyboard controls and the tape still at the first marker. Original 128K loads continuously to tape end and Level 1 responds to Kempston movement, jumping and sword attacks. Later stage handoffs were not checked (`Thundercats (Encore).tzx`) |
| 🟢 | Tir Na Nog (Gargoyle) | `.tzx` | Stock 48K reaches tape end. Entering the game from Options opens the playable plain with Instant On and Off (`Tir Na Nog (Gargoyle).tzx`) |
| 🟢 | Tir Na Nog (Rebound) | `.tzx` | Stock 48K reaches tape end. Entering the game from Options opens the playable plain with Instant On and Off (`Tir Na Nog (Rebound).tzx`) |
| 🟢 | Tokyo Gang (Spanish TAP) | `.tap` | Both modes finish loading. `1` starts the first street scene with the character and countdown HUD (`Tokyo Gang (Spanish).tap`) |
| 🟢 | Toobin' (Hit Squad tape) | `.tzx` | The tape reaches End and starts a one-player river run in stock 48K and original 128K. Keyboard paddling changes the player's position and score compared with an idle run (`Toobin' (Hit Squad).tzx`) |
| 🟢 | Top Cat in Beverly Hills Cats (Hi-Tec original) | `.tzx` | Stock 48K reaches tape end with Instant On and Off. Selecting Kempston and Continue enters the opening room with Instant Off (`Top Cat In Beverly Hills Cats (Hi-Tec, OR).tzx`) |
| 🟢 | Top Gun (Hit Squad and Ocean original) | `.tzx` | Both tapes end. Enter from the options advances to the cockpit in stock 48K and original 128K (`Top Gun (Hit Squad).tzx`, `Top Gun (Ocean, OR).tzx`) |
| 🟢 | Total Recall (Hit Squad) | `.tzx` | Original 128K with Instant On and Off: the tape reaches End. Press Space at the title, select Kempston with `4` and press Fire. Quaid moves left and right and attacks in the opening street. Stock 48K resets after the loading screen as expected for this 128K-only release (`Total Recall (Hit Squad).tzx`) |
| 🟢 | Total Recall (Ocean original) | `.tzx` | Original 128K with Instant On and Off: the tape reaches End. Press Space at the title, select Kempston with `4` and press Fire. Quaid moves left and right and attacks in the opening street. Stock 48K resets after the loading screen as expected for this 128K-only release (`Total Recall (Ocean, OR).tzx`) |
| 🟠 | Toyota Celica GT Rally (GBH, Side 1) | `.tzx` | Stock 48K reaches the turn-tape-over prompt with Instant On and Off. Swapping to Side 2 without resetting advances to Preferences in both settings. Instant Off reaches the practice cockpit at Start Your Engine; driving was not confirmed (`Toyota Celica GT Rally (GBH) s1.tzx`) |
| 🟠 | Toyota Celica GT Rally (GBH, Side 2) | `.tzx` | Stock 48K reads this side in the live Side 1 session with Instant On and Off. Instant Off advances from Preferences to the practice cockpit; driving was not confirmed (`Toyota Celica GT Rally (GBH) s2.tzx`) |
| 🟢 | Trailblazer (Gremlin original) | `.tzx` | Stock 48K and original 128K reach tape end with Instant On and Off. The ROM preserves the recorded pause between the CODE loader and the custom pilot. Play the Game starts the Easy Going course and the timer advances with the tape ended (`Trailblazer (Gremlin, OR).tzx`) |
| 🟢 | Trailblazer (Ricochet) | `.tzx` | Stock 48K and original 128K reach tape end with Instant On and Off. Play the Game starts the Easy Going course and the timer advances with the tape ended (`Trailblazer (Ricochet).tzx`) |
| 🟢 | Trantor (Go! original) | `.tzx` | Stock 48K and original 128K reach tape end and finish the opening animation. Space cycles the menu icons and Enter selects one. After redefining the keyboard controls and selecting Play, Trantor moves in both directions and fires the flamethrower against active enemies with the tape ended (`Trantor (Go!, OR).tzx`) |
| 🟢 | Trashman (New Generation original) | `.tzx` | Stock 48K and original 128K both load to tape end. All five Montague Road bins were emptied and returned, and the next round at Pulteney Road was offered (`Trashman (New Generation, OR).tzx`) |
| 🟢 | Travel with Trashman (New Generation original) | `.tzx` | Stock 48K and original 128K both load to tape end. Completed the single-player visa application, flew from London to Paris, caught all 50 frogs and returned to the map with Paris marked `Job completed` (`Travel with Trashman (New Generation, OR).tzx`) |
| 🟢 | The Way of the Exploding Fist (Melbourne House original and Ricochet) | `.tzx` | Both releases complete their multi-file load and reach the animated title screen; explicit BASIC CODE destinations override conflicting header addresses |
| 🟠 | TT Racer (Digital Integration original, Lenslok) | `.tzx` | Stock 48K ends the tape with Instant On and Off and starts the Lenslok alignment prompt. No authenticated gameplay check was made (`TT Racer (Digital Integration, OR, Lenslok).tzx`) |
| 🟢 | Turbo Esprit (Durell original, side 2) | `.tzx` | ROM-driven loading and the explicit copyright prompts advance to the city-selection menu |
| 🟢 | Turbo Out Run | `.tap` | In 128K, native ROM loading reaches the start screen and stops automatically. A timer-assisted gameplay run advances from New York to Washington: the tape resumes automatically, then stops again during Washington gameplay without consuming the following Pittsburgh record |
| 🟠 | Turrican 2 (Kixx) | `.tzx` | Original 128K, Instant On and Off: press Space at the title, keep keyboard selected and **wait for the status panel** before pressing F5. Playing at the first Start Tape prompt can miss the level header. The tape stops before the next record. Verified movement (`O`/`P`), jumping (`Q`) and firing (Space) in Level 1. Stock 48K resets before reading the level with either setting, even with the tape stopped. Fuse with traps off reproduces the reset: the loader tries to page in RAM bank 6 and jumps to `F010` (`Turrican 2 (Kixx).tzx`) |
| 🟢 | Turrican (Kixx) | `.tzx` | Stock 48K and original 128K, Instant On and Off: press Space at the title, then Space again at **Press Fire to Start**. At **Loading Level 1 / Press Fire**, press Space and resume with F5. Level 1 loads and the tape stops before the next record. Verified movement with `O` and `P` and firing with Space (`Turrican (Kixx).tzx`) |
| 🟢 | Universal Hero (Mastertronic original) | `.tzx` | Loads, stops tape playback automatically, and enters gameplay in both 48K and 128K. Raw loads that require real ROM behavior run through the tape signal |
| 🟢 | Uridium and Uridium Plus (Hewson original) | `.tzx` | Both releases preserve their intentionally malformed BASIC headers under native ROM loading and reach the animated title sequence from 48K and 128K startup; Uridium auto-stops at its completed handoff and Uridium Plus ends cleanly |
| 🟢 | V (Ocean original) | `.tzx` | Native ROM loading completes, ends the tape cleanly, and reaches the control-selection menu |
| 🟢 | Virus (Firebird original) | `.tzx` | Mounted protected loading completes, ends the tape cleanly, and reaches the title/input prompt |
| 🟢 | Vixen (Martech original, sides 1 and 2) | `.tzx` | Both sides independently reach the control-selection menu and stop at their appropriate handoff boundaries |
| 🟠 | Viz: The Computer Game (Tronix, Tape 1 Side 1) | `.tzx` | Stock 48K reaches control selection and requests Tape 1 Side 2 with Instant On and Off. With Instant Off the live Side 2 swap advances to the request for Tape 2 Side 2 (`Viz - The Computer Game (Tronix) t1s1.tzx`) |
| 🟠 | Viz: The Computer Game (Tronix, Tape 1 Side 2) | `.tzx` | Stock 48K reads the side through its marker when checked separately with Instant On and Off. In the live session with Instant Off this side advances to the Tape 2 Side 2 request (`Viz - The Computer Game (Tronix) t1s2.tzx`) |
| 🟠 | Viz: The Computer Game (Tronix, Tape 2 Side 1) | `.tzx` | Stock 48K reads the side to a recorded marker with Instant On and Off. Its gameplay handoff was not reached (`Viz - The Computer Game (Tronix) t2s1.tzx`) |
| 🟠 | Viz: The Computer Game (Tronix, Tape 2 Side 2) | `.tzx` | Stock 48K reads the side to a recorded marker with Instant On and Off. Its gameplay handoff was not reached (`Viz - The Computer Game (Tronix) t2s2.tzx`) |
| 🟠 | Wake Me Up! (English v2.0) | `.tap` | The tape ends in stock 48K. Skipping the animated intro reaches the Options, Help and Play menu; playable movement was not confirmed (`WAKEMEUP ENG 2.0.tap`) |
| 🟢 | Wanted! Monty Mole (Gremlin original) | `.tzx` | In 48K mode, the ROM-driven continuation completes, ends the tape cleanly, reaches the options menu, and enters gameplay |
| 🟢 | WEC Le Mans (Imagine original, sides A and B) | `.tzx` | Protected loading reaches active racing in both machine modes. The 128K load consumes side A completely; in 48K mode, gameplay reaches the side-B request, the first side-B record stops at its explicit marker, and the later manual resume consumes the final record before the game reaches its high-score screen |
| 🟢 | Where Time Stood Still | `.tap` | Reaches the control menu in 128K and reports tape end. Rewinding leaves the tape stopped at the first block without resetting the running game |
| 🟢 | Who Dares Wins II (Alligata original and Alternative) | `.tzx` | Both tapes end in stock 48K. Select Kempston with `K` and press Fire to start. Movement and firing work in the first scrolling area (`Who Dares Wins II (Alligata, OR).tzx`, `Who Dares Wins II (Alternative).tzx`) |
| 🟢 | Wild West Hero (Timescape original) | `.tzx` | Stock 48K reaches tape end. Select keyboard, then one player, to reach the live arena (`Wild West Hero (Timescape, OR).tzx`) |
| 🟢 | Willy's New Mansion: Special Edition | `.tap`, `.tzx` | Both formats reach the difficulty-selection menu and remain stable |
| 🟢 | Wizball (Hit Squad and Ocean original) | `.tzx` | Both tapes stop at the recorded marker in stock 48K. Selecting Kempston and pressing Fire starts Level 1 and reaches the live playfield without resuming the tape (`Wizball (Hit Squad).tzx`, `Wizball (Ocean, OR).tzx`) |
| 🟢 | Wizball (TAP) | `.tap` | In stock 48K with Instant tape loading On and Off, the tape ends before gameplay. Press Enter to reach the options menu, select `3` (Kempston), then press Fire at `GET READY!`. Level 1 responds to steering and firing. The same start sequence works on both verified TZX releases, which stop at their recorded markers instead of reaching tape end (`wizball.tap`) |
| 🟠 | WWF WrestleMania (Ocean original, Side 1) | `.tzx` | Stock 48K stops at the keypress prompt and resumes to the wrestler selector with Instant On and Off. Original 128K with Instant Off reaches the same selector. Stock 48K with Instant Off advances to the player menu, but the header is garbled and a match was not confirmed (`WWF WrestleMania (Ocean, OR) s1.tzx`) |
| 🟠 | WWF WrestleMania (Ocean original, Side 2) | `.tzx` | Stock 48K reads to tape end when checked separately with Instant On and Off. The attempted live swap with Instant Off left the game at its play-tape prompt; the correct match-loading handoff was not confirmed (`WWF WrestleMania (Ocean, OR) s2.tzx`) |
| 🟢 | Yabba Dabba Doo! (Bug-Byte and Quicksilva original) | `.tzx` | Both tapes reach End and enter the opening Flintstones playfield in stock 48K (`Yabba Dabba Doo! (Bug-Byte).tzx`, `Yabba Dabba Dooo! (Quicksilva, OR).tzx`) |
| 🟢 | Yie Ar Kung-Fu (Hit Squad and Imagine original) | `.tzx` | Both tapes reach End in stock 48K. One-player start advances to the first fight against Buchu (`Yie Ar Kung - Fu (Hit Squad).tzx`, `Yie Ar Kung Fu (Imagine, OR).tzx`) |
| 🟢 | Yie Ar Kung-Fu II (Imagine original) | `.tzx` | Stock 48K reaches tape end. Choose Kempston with `3`, wait for the player menu, then press `1` to reach Stage 1 fighting (`Yie Ar Kung Fu II (Imagine, OR).tzx`) |
| 🟠 | Yogi Bear (Alternative and Piranha original) | `.tzx` | Both tapes end in stock 48K and display the animated control and credit panels. Gameplay was not confirmed (`Yogi Bear (Alternative).tzx`, `Yogi Bear (Piranha, OR).tzx`) |
| 🟢 | Yogi Bear and Friends in the Greed Monster (Hi-Tec original) | `.tzx` | Stock 48K stops automatically at the control menu. Kempston selection starts the treasure hunt and the in-game timer advances without resuming the tape (`Yogi Bear And Friends - In The Greed Monster (Hi-Tec, OR).tzx`) |
| 🟢 | Yogi's Great Escape (Hi-Tec original, sides 1 and 2) | `.tzx` | Verified in stock 48K with Instant tape loading On and Off. Select `1` (Continue), change to Side 2 at the `PRESS PLAY ON THE TAPE` prompt without resetting, then press `F5`. Side 2 stops at its recorded marker. Press Enter at `STOP THE TAPE` and again at the Jellystone Park introduction. Yogi moves left and right in the opening stage while the tape stays stopped (`Yogi's Great Escape (Hi-Tec, OR) s1.tzx`, `Yogi's Great Escape (Hi-Tec, OR) s2.tzx`) |
| 🟢 | Zynaps (original, Erbe, Erbe Serie Leyenda, and TAP) | `.tap`, `.tzx` | In 48K, all four copies enter gameplay. The three TZX tapes end cleanly; the TAP automatically stops at the game handoff |
| 🟢 | Zzoom (Big Box, sides 1 and 2, and TAP) | `.tap`, `.tzx` | In 48K, all four copies complete fast loading and enter gameplay; Side 2 also loads directly without a side swap |

## Snapshots

| Status | Title / file | Format | Verified checkpoint and notes |
| :---: | --- | --- | --- |
| 🟢 | 1942 | `.z80` | The one-player start enters the first flight and runs through a player loss. The separate keyboard option opens key definition (`1942.z80`) |
| 🟢 | 1943: The Battle of Midway | `.z80` | Starts a one-player game and reaches the scrolling aerial combat stage (`1943 - The Battle of Midway.z80`) |
| 🟢 | 3D Starstrike | `.sna`, `.z80` | Both snapshots enter the animated cockpit sequence and progress into the enemy-base attack (`3D Starstrike.sna`, `3D Starstrike.z80`) |
| 🟢 | 720 Degrees | `.sna` | Snapshot reaches the control-selection screen and remains stable for 2,000 frames (`720°.sna`) |
| 🟢 | Airwolf | `.sna` | Snapshot reaches the illustrated title screen and remains stable for 2,000 frames (`airwolf.sna`) |
| 🟢 | Alien | `.z80` | Snapshot reaches the illustrated title screen and remains stable for 2,000 frames with sustained audio output (`alien.z80`) |
| 🟢 | Amaurote | `.z80` | Both snapshots reach the title screen and remain stable for 2,000 frames; the 128K image produces sustained AY audio (`Amaurote.z80`, `Amaurote 128.z80`) |
| 🟢 | Army Moves | `.z80` | Restores to the control and play menu (`Army Moves.z80`) |
| 🟢 | Ant Attack | `.sna` | Snapshot reaches the gender-selection prompt and remains stable for 2,000 frames (`Ant Attack.sna`) |
| 🟢 | Batman: The Caped Crusader: A Fete Worse Than Death | `.sna` | Restores the control menu. Selecting keyboard enters the opening cave (`Batman - A Fete Worse than Death!.sna`). |
| 🟢 | Batman: The Caped Crusader: Idiots Play to Win (demo) | `.z80` | Restores the titled control menu and starts gameplay in the Batcave. This is a cut-down variant of A Bird in the Hand, not a separate retail game (`Batman - Idiots Play to Win (_).z80`). |
| 🟢 | Castle Master | `.sna` | Restores the character selector. Choosing the Prince and pressing Enter reaches the exterior with responsive movement and turning. |
| 🟢 | Castle Master II: The Crypt | `.sna` | Restores the game options. Keyboard selection and Enter start in the crypt, with a responsive 3D view. |
| 🟢 | Cesta Bojovnika (Slovak) | `.sna` | Restores the menu in stock 48K. Keyboard selection and start reach the opening forest scene, where the player responds to movement (`Cestaboj (Slovak).sna`). |
| 🟢 | Chiller | `.z80` | Keyboard selection and start reach the Forest stage. |
| 🟢 | Cholo | `.z80` | Restores the control selector and enters the robot interface after selecting keyboard (`cholo.z80`). |
| 🟢 | Chronos | `.sna` | Restores the title. Opening the controls menu and pressing `5` starts the first scrolling stage (`Chronos.sna`). |
| 🟢 | Chubby Gristle (Z80) | `.z80` | Restores the animated title; keyboard selection starts the first playable room. |
| 🟢 | Chuckie Egg 2 | `.z80` | Restores the instructions screen. Advance to the high-score menu, then press `P` to start in the opening street. |
| 🟢 | Classic Adventure 1 | `.sna` | Restores the roadside prompt; `EAST` moves into the building and opens the next prompt (`Classic Adventure 1.sna`). |
| 🟢 | Codename Mat | `.sna`, `.z80` | Both formats restore the control menu. Selecting the controls and difficulty starts the cockpit simulation (`Codename Mat.sna`, `mat.z80`). |
| 🟢 | Codename Mat II | `.z80` | Restores the control menu and starts the cockpit. Keyboard throttle responds, as on the original tape (`mat2.z80`). |
| 🟢 | Crazy Cars (Kempston selection) | `.sna` | Restores the Level 1 start prompt. Kempston fire starts the race; acceleration and steering move the car and advance the score. |
| 🟢 | Dark Castle (+2A/+3 snapshot) | `.z80` | The unmodified snapshot restores the title and enters the first room in +2A and +3 modes. Verified walking and lighting a match in both modes, and jumping in +3. Its version 3 header uses +3-family mode 7 with the +2A modifier (`Dark Castle.z80`). |
| 🟢 | Dark Star | `.sna` | Restores the options menu; starting a session opens the cockpit (`Dark Star.sna`). |
| 🟠 | Deus Ex Machina (parts 1 and 2) | `.sna` | Both snapshots restore programme screens; the audio-synchronised sequence and part handoff were not checked. |
| 🟢 | Doomdark's Revenge | `.sna` | Advances from the title to Luxor's character view at the Gate of Varenorn (`Doomdark's Revenge.sna`). |
| 🟢 | Dream Warrior | `.sna`, `.z80` | Both formats restore to the title and start the first stage. Left and right movement scroll the arena as on tape (`dream warrior.sna`, `dream.z80`). |
| 🟢 | Dun Darach | `.sna` | Restores the options menu in stock 48K. Selecting option 1 enters the city, and walking scrolls the street. |
| 🟢 | Everyone's a Wally | `.sna` | Keyboard selection and start enter the game and show Wally's inventory and endurance display. |
| 🟢 | Excalibur | `.sna` | Restores at the retry prompt. In stock 48K, answer `Y` and press Enter, then enter `LOOK` to inspect the hut and `NORTH` to reach the grass-bordered track. Both checkpoints were reproduced in Fuse. Answering `N` at the retry prompt exits to the Sinclair start screen (`exalibur.sna`). |
| 🟢 | Fairlight | `.z80` | Restores the title. Isvar crosses the opening courtyard and enters the stairwell. |
| 🟢 | Fairlight II (Z80 and two SNA snapshots) | `.z80`, `.sna` | Both title snapshots start play and allow a room transition. The in-game SNA resumes with responsive movement. |
| 🟢 | Firelord | `.sna` | Restores the selection menu. Keyboard selection and Start lead to responsive movement in the opening woodland area. |
| 🟢 | Fist II | `.sna` | Restores the player options. Selecting Kempston and Play starts the jungle, where movement and kicks respond. |
| 🟢 | Gremlins: The Adventure | `.sna` | Restores the bedroom. Entering `GO DOWN` moves to the living room and opens the next command prompt. |
| 🟢 | Gutz | `.z80` | Restores the title and starts the first cavern. Keyboard movement scrolls the playfield. |
| 🟠 | Lotus Esprit Turbo Challenge | `.sna` | Restores the title; racing not verified. |
| 🟢 | Marble Madness Deluxe Edition | `.sna` | Restores the options menu, starts the first course, and responds to steering with the timer running. |
| 🟢 | Micronaut One | `.z80` | Restores the opening prompt, starts Level 1, and responds to flight controls in the Tunnels of Ceres. |
| 🟢 | Moon Magic 2: Sponge | `.z80`, `.sna` | Both formats restore the main control room. Entering `WEST` moves to the bridge and leaves the adventure at a new command prompt. |
| 🟢 | The Artist II | `.sna` | Resumes in keyboard mode despite the retained LOADING banner. Kempston pointer movement and button reads are verified after selecting **Extras → KEMPS MOUSE**. The snapshot was saved without the program's AMX startup flag; use the verified +3 disk for AMX (`artist2.sna`) |
| 🟢 | Athena | `.sna` | Snapshot reaches the active title/game screen and remains stable for 2,000 frames (`athena.sna`) |
| 🟢 | Auf Wiedersehen Monty | `.sna`, `.z80` | Both snapshots reach the control menu and remain stable for 2,000 frames |
| 🟢 | Automania | `.sna` | Enter starts the assembly floor with active conveyor hazards in stock 48K (`Automania.sna`) |
| 🟢 | Back to Skool | `.sna` | Snapshot reaches the active demonstration screen and remains stable for 2,000 frames |
| 🟢 | Barbarian / Barbarian II | `.sna` | Both snapshots reach their complete title or demonstration-selection screens and remain stable for 2,000 frames |
| 🟢 | Basket Master (Dinamic) | `.sna` | Stock 48K restores the Spanish release, and one-player selection reaches a live match with the timer and scoring active (`Fernando Martin Basket Master (Dinamic).sna`) |
| 🟢 | Beach-Head | `.sna` | Restores in stock 48K; one-player start and name entry open the fleet map (`Beach Head.sna`) |
| 🟢 | Blackbeard | `.sna` | Restores in stock 48K, advances through the control menu and starts in the opening ship room (`Blackbeard.sna`) |
| 🟢 | Barry Burger | `.z80` | Snapshot reaches active gameplay and remains stable for 2,000 frames with sustained audio output (`hamburge.z80`) |
| 🟠 | Blue Thunder (48K snapshots) | `.sna` | Both restore to the mission and control screen; keyboard selection did not establish gameplay (`Blue Thunder-2.sna`, `Blue Thunder.sna`) |
| 🟠 | Bobby Bearing | `.sna` | In stock 48K, the snapshot advances to the `EXTRA KEYS` screen, rather than the animated selector reached from tape. Tested input, including the tape's `0` start key, did not reach gameplay. Fuse shows the same screen. Use the verified tape for gameplay (`bobby.sna`) |
| 🟢 | Bobsleigh | `.sna` | Stock 48K accepts event selection and reaches the first-person sled view and timed race results (`bobslgh.sna`) |
| 🟢 | Bomb Jack | `.sna` | Stock 48K one-player start reaches the pyramid stage and gameplay (`bombjack.sna`) |
| 🟢 | Bomb Jack II | `.sna` | Stock 48K one-player start reaches the first platform stage (`bombjac2.sna`) |
| 🟢 | The Boggit (Part 1) | `.sna` | Stock 48K advances from the credits to Bimbo's opening room and its command prompt (`boggit-1.sna`) |
| 🟠 | The Boggit (Parts 2 and 3) | `.z80` | Both snapshots reach their saved-data prompts. Restoring a position saved in the previous part was not tested (`boggit-2.z80`, `boggit-3.z80`) |
| 🟢 | Bored of the Rings (Part 1) | `.sna` | The snapshot reaches Fordo's opening party field. A direction command produces an in-game response and returns to the parser (`bored of the rings-1.sna`) |
| 🟠 | Bored of the Rings (Parts 2 and 3) | `.sna` | Both snapshots restore to a password prompt. The correct prior-part passwords and gameplay were not tested (`bored of the rings-2.sna`, `bored of the rings-3.sna`) |
| 🟢 | Candy | `.z80` | Snapshot reaches the illustrated title screen and remains stable (`CANDY.Z80`) |
| 🟢 | Captain America Defies the Doom Tube | `.z80` | Snapshot reaches the complete title screen and remains stable |
| 🟢 | Bubble Bobble | `.sna` | Restores in stock 48K and starts one-player Round 1 (`Bubble Bobble.sna`) |
| 🟢 | Bugsy | `.sna` | Stock 48K restores to Chicago outside Deviney's Bar. The parser accepts `I` and reports the starting inventory (`bugsy.sna`) |
| 🟢 | Captain Blood | `.z80` | Snapshot reaches the controller-selection menu and remains stable for 2,000 frames (`Captain Blood.z80`) |
| 🟢 | Castlevania (Spanish translation) | `.z80` | Snapshot reaches the illustrated story opening and remains stable for 2,000 frames (`Castlevania si en.z80`) |
| 🟢 | Cauldron / Cauldron II | `.sna`, `.z80` | Both snapshots reach their control menus and remain stable |
| 🟢 | CD Player | `.sna` | Snapshot loads and runs responsively with good audio (`cdplayer.sna`) |
| 🟢 | Chase HQ | `.z80` | Snapshot reaches the options prompt and remains stable (`chasehq.z80`) |
| 🟢 | Chuckie Egg | `.sna` | The snapshot restores in 48K and enters timed Level 1 gameplay with keyboard input (`Chuckie Egg.sna`) |
| 🟢 | Cliff Hanger | `.sna` | Snapshot reaches the control-selection menu and waits for deliberate input; an unassigned Kempston interface remains neutral |
| 🟢 | Contact Sam Cruise | `.sna` | Snapshot reaches active gameplay and remains stable |
| 🟢 | Contact Sam Cruise (Z80) | `.z80` | Restores to the street and keyboard movement enters a building (`samcrui.z80`) |
| 🟢 | Cybernoid: The Fighting Machine | `.sna`, `.z80` | Both snapshots reach the title/control screen; the 128K Z80 remains responsive with good AY audio (`Cybernoid_The_Fighting_Machine_1988_Hewson_Consultants_a_128K.z80`) |
| 🟢 | Dan Dare | `.sna` | Snapshot reaches the title screen and remains stable for 2,000 frames (`dandare.sna`) |
| 🟢 | Dan Dare III | `.sna` | Snapshot reaches the controller-selection menu and remains stable for 2,000 frames (`dandare3.sna`) |
| 🟢 | Danger Mouse in Double Trouble | `.z80` | Fresh stock 48K capture from the verified original tape. Restores the clean control menu, starts the jungle stage, and accepts input through the first scored encounter (`dm.z80`). |
| 🟢 | Danger Mouse in The Black Forest Chateau | `.sna` | The 48K snapshot advances through the flight sequence to the interactive log-cabin choices (`danger mouse black forest.sna`) |
| 🟢 | Dark Side | `.sna` | Keyboard input starts the Regulus mission and moves and turns the player (`darkside.sna`) |
| 🟢 | Death Trap (Video Showcase) | `.z80` | Speed and control selection work; a played round reaches the `PLAYER 1 LOST` result (`Death Trap (Video Showcase).z80`) |
| 🟢 | Donkey Kong | `.z80` | Snapshot reaches the control menu and remains stable (`DONKKONG.Z80`) |
| 🟢 | Donkey Kong (Ocean) | `.sna` | Snapshot reaches the game/control menu and remains stable for 2,000 frames (`Donkey Kong (Ocean).sna`) |
| 🟢 | Driller | `.sna` | The snapshot restores at control selection; keyboard input starts the timed Amethyst mission and changes the viewpoint (`driller.sna`) |
| 🟢 | Dynamite Dan | `.sna` | Snapshot reaches the control-selection menu and remains stable for 2,000 frames (`dynamite-dan.sna`) |
| 🟢 | Dynamite Dan II | `.sna` | Snapshot reaches the title screen and remains stable for 2,000 frames (`dynamite dan 2.sna`) |
| 🟢 | Elite | `.sna`, `.z80` | Both snapshots reach the commander prompt and remain stable (`Elite.sna`, `Elite128.z80`) |
| 🟢 | Exolon | `.sna`, `.szx`, `.z80` | All three snapshot forms load and reach the title/control screen; the SNA and Z80 run with 128K audio |
| 🟢 | Feud | `.z80` | Snapshot reaches the control menu and remains stable |
| 🟢 | Flying Shark | `.sna` | Repaired from the matching original tape image; player selection, active gameplay, repeated fire, life loss, and the high-score screen pass a 1,500-frame acceptance run (`flyshark.sna`) |
| 🟢 | Football Manager | `.sna` | Restores to club selection and advances through difficulty and team setup to animated league match highlights in stock 48K and original 128K (`football.sna`) |
| 🟢 | Frankie Goes to Hollywood | `.sna` | Snapshot reaches the control menu and remains stable |
| 🟢 | Fred | `.z80` | From both 48K and 128K startup selections, the snapshot resumes at the control menu, accepts keyboard and start selections, and reaches active gameplay (`Fred.z80`) |
| 🟢 | Game Over (English) | `.sna` | Selecting Play enters the first area and the run continues with enemies moving on screen (`Game Over (English).sna`) |
| 🟢 | Garfield | `.sna` | Snapshot reaches the illustrated control-selection menu and remains stable for 2,000 frames (`garfield.sna`) |
| 🟢 | Gauntlet | `.sna` | Fire joins the game; keyboard input moves the Warrior in the opening dungeon (`Gauntlet.sna`) |
| 🟢 | Ghostbusters | `.z80` | Keyboard selection, franchise setup, vehicle and trap purchases, and the transition into the driving sequence were verified (`Ghostbusters.z80`) |
| 🟢 | Ghosts 'n Goblins | `.z80` | Starts the game from the menu and enters the graveyard, with the stage timer running and movement responding (`Ghosts n Goblins.z80`) |
| 🟢 | Ghouls 'n Ghosts | `.z80` | Starts the first stage and runs with the timer active and enemies on screen (`Ghouls n Ghosts.z80`) |
| 🟢 | Glider Rider | `.sna` | Snapshot reaches the control-selection screen and remains stable |
| 🟢 | Gods | `.sna`, `.z80` | Both snapshots reach the complete title screen and remain stable |
| 🟢 | Gryzor | `.sna` | Stock 48K restores to the control menu, starts the opening jungle stage and reaches a player loss and respawn (`gryzor.sna`) |
| 🟢 | Green Beret | `.sna`, `.z80` | Both snapshots reach the control-selection screen and remain stable |
| 🟢 | Harrier Attack | `.sna` | Snapshot reaches the illustrated skill-selection screen and remains stable for 2,000 frames |
| 🟢 | Halls of the Things | `.sna` | Restores to the maze and control-selection menu (`Halls Of The Things.sna`) |
| 🟢 | Heavy on the Magick | `.sna`, `.z80` | Both snapshots reach the introductory advice screen (`Heavy On The Magick.sna`, `Heavy On The Magick.z80`) |
| 🟢 | Herbert's Dummy Run | `.sna`, `.z80` | Both snapshots restore to the illustrated title and press-any-key prompt (`Herbert.sna`, `Herbert's Dummy Run.z80`) |
| 🟢 | How to Be a Complete Bastard | `.z80` | Stock 48K restores the artwork, Space advances to the menu, and `6` starts the house-party scene (`Bastard 48k.Z80`) |
| 🟢 | Hunchback | `.sna` | Restores to the illustrated title (`hunchbck.sna`) |
| 🟢 | Hydrofool | `.z80` | Snapshot reaches the control-selection menu and remains stable for 2,000 frames |
| 🟢 | Ikari Warriors | `.sna`, `.z80` | Both snapshots reach the control/title screen and remain stable |
| 🟢 | Into the Eagle's Nest | `.sna` | Snapshot reaches the control screen and remains stable for 2,000 frames with sustained audio output (`eaglenes.sna`) |
| 🟢 | Jack the Nipper | `.sna`, `.z80` | Both snapshots reach stable menu/game screens and remain stable for 2,000 frames (`Jach The Nipper.sna`, `Jack The Nipper.z80`) |
| 🟢 | Jack the Nipper II: In Coconut Capers | `.z80` | Snapshot reaches the title screen and remains stable for 2,000 frames (`jacknip2.z80`) |
| 🟢 | Jet Set Willy | `.z80`, `.sna` | All three variants reach active title/game screens and remain stable (`JETSETW1.Z80`, `jsw013 (2016 edition, bugfixed).sna`, `jswx.sna`) |
| 🟢 | Jet Set Willy April | `.z80` | Snapshot loads and executes (`JSWAPRIL.Z80`) |
| 🟢 | Jet Set Willy II | `.sna` | Snapshot restores to BASIC with `RANDOMIZE USR 25762`; submitting the restored line and running it reaches the Jet Set Willy II title screen (`jsw2.sna`) |
| 🟢 | Knight Lore | `.sna`, `.z80` | The SNA and Z80 both reach an active opening room after keyboard input (`Knight Lore.sna`, `Knight Lore.z80`) |
| 🟢 | Knight Rider | `.sna` | Restores to the mission and control menu (`knightri.sna`) |
| 🟢 | Joe Blade 3 | `.sna` | The standard snapshot reaches its control menu and the hacked snapshot reaches its cheat prompt; both remain stable for 2,000 frames (`joeblade3.sna`, `joblade3 (hacked).sna`) |
| 🟢 | Kokotoni Wilf | `.sna` | Snapshot reaches the complete Elite/Kokotoni Wilf title screen and remains stable for 2,000 frames (`kokotoni_wilf.sna`) |
| 🟢 | Kong | `.z80` | As on the 48K tape, `2`, `0` and Kempston Fire start the first stage. Moving and jumping work (`Kong.z80`) |
| 🟢 | Kong Strikes Back | `.sna` | `S` starts the fairground round in 48K. The player moves and the timer counts down as on the tape (`kong2.sna`) |
| 🟢 | Lunar Jetman | `.z80` | Snapshot reaches the game-selection menu and remains stable for 2,000 frames (`Lunar Jetman (1983)(Ultimate).z80`) |
| 🟢 | Mario Bros | `.sna` | Stock 48K starts a one-player game from the Ocean splash. Default movement and jumping work, and clearing Phase 1 advances to `PHASE 2`, as on the Ocean tape (`Mario Bros.sna`) |
| 🟢 | Marsport | `.sna` | Choosing `1` opens the first corridor and keyboard actions update the viewport (`marsport.sna`) |
| 🟢 | Mikie | `.sna` | In stock 48K, choosing Kempston and pressing Fire starts the classroom. Movement responds during play (`Mikie.sna`). |
| 🟢 | Milk Race | `.z80` | Advances from the route map into the timed cycle race (`Milk Race.z80`) |
| 🟢 | Shao Lin's Road | `.sna` | In stock 48K, `1` selects keyboard and `5` starts the first arena (`shaolinr.sna`) |
| 🟢 | Sherlock | `.sna` | Both 48K snapshots enter the opening sitting-room scene and accept command input (`sherloc.sna`, `sherlock.sna`) |
| 🟢 | Starbike | `.sna` | In stock 48K, the same control-options sequence as the tape starts one-player flight. The bike responds to thrust and steering in both directions, and combat increases the score (`starbike.sna`) |
| 🟢 | Terrormolinos | `.sna` | In stock 48K, input advances past the introduction to the hallway and reaches the command prompt (`termolin.sna`) |
| 🟠 | The Fall Guy | `.sna` | Restores the title/credits screen; gameplay not exercised. |
| 🟢 | The Incredible Shrinking Fireman | `.sna`, `.z80` | Both snapshots restore the control menu and start the first room. Kempston movement progresses to The Stretching Plant room. |
| 🟢 | Three Weeks in Paradise | `.sna` | Entering the game from the keyboard menu reaches the opening jungle in stock 48K (`3weeks.sna`) |
| 🟢 | Three Weeks in Paradise (twip) | `.z80` | Stock 48K restores the title and starts the opening jungle (`twip.z80`) |
| 🟢 | Through the Trapdoor | `.sna` | In stock 48K, `S` starts the first room and keyboard input changes the scene (`tttdoor.sna`) |
| 🟠 | Thrust | `.z80` | Restores to the key setup and reaches the in-game HUD or high-score screen. Sustained flight was not confirmed for the snapshot (`thrust.z80`) |
| 🟢 | Thrust II (thrust2 snapshot) | `.sna` | Stock 48K starts a player-controlled run from the attract screen. Thrust and turning change the ship's position and heading compared with an idle run (`thrust2.sna`). |
| 🟢 | Thrust II (thrustii snapshot) | `.sna` | Stock 48K reaches the first field with a live HUD; `P` thrusts and `Q` turns the ship, matching the Firebird tape in 48K (`thrustii.sna`) |
| 🟢 | Thundercats (128K snapshot) | `.z80` | Both filenames contain the same SHA-256 content. In original 128K, choose joystick and Kempston at the title, then press Fire. Level 1 starts and responds to movement and jumping (`Thundercats 128.z80`, `TCATS128.Z80`). |
| 🟢 | Thundercats (48K snapshots) | `.sna` | Both stock 48K snapshots start Level 1 after keyboard setup and respond to movement during the first enemy encounter (`thuncats.sna`, `thunderc.sna`). |
| 🟢 | Tir Na Nog | `.sna` | Stock 48K restores the options and enters the opening plain (`tir-na-nog.sna`) |
| 🟢 | Tokyo Gang (Spanish snapshot) | `.sna` | Stock 48K accepts `1` and reaches the first street scene with the running countdown (`Tokyo Gang (Spanish).sna`) |
| 🟢 | Top Cat in Beverly Hills Cats | `.z80` | Stock 48K restores the title. Selecting Kempston and Continue enters the opening room (`Top Cat.z80`) |
| 🟢 | Top Gun | `.sna` | Stock 48K reaches the cockpit after selecting the players and controls (`topgun.sna`) |
| 🟢 | Total Eclipse II: The Sphinx Jinx | `.sna` | Select keyboard and press Enter in stock 48K to enter the 3D opening area (`totalec2.sna`) |
| 🟢 | Trantor | `.sna` | Stock 48K finishes the opening animation and reaches the same menu as the tape. Redefining the keys and selecting Play gives responsive movement and flamethrower combat in the opening stage (`Trantor.sna`) |
| 🟢 | Trashman | `.sna` | Stock 48K matches the tape through all five Montague Road bins and the Pulteney Road briefing (`Trashman.sna`) |
| 🟢 | WEC Le Mans | `.sna` | Snapshot reaches the control-selection menu and remains stable (`lemans.sna`) |
| 🟢 | Match Day II | `.sna` | Snapshot reaches the options screen and remains stable for 2,000 frames (`matchda2.sna`) |
| 🟢 | Mayhem | `.sna` | Snapshot reaches the title screen and remains stable (`MAYHEM.SNA`) |
| 🟢 | Movie | `.sna` | Keyboard input advances the intro to the opening isometric room with the player and action HUD (`movie.sna`) |
| 🟢 | Mugsy | `.sna` | Advances through the interactive comic to the in-game financial report (`Mugsy.sna`) |
| 🟢 | Mugsy's Revenge | `.sna` | Reaches the hiring dialogue and responds to text input (`mugsyii.sna`) |
| 🟢 | Nebulus | `.z80` | Snapshot reaches the stable title/high-score screen and remains stable for 2,000 frames with sustained audio output (`nebulus.z80`) |
| 🟢 | Nifty Lifty | `.sna` | Restores to the speed and control-selection prompt (`nifty.sna`) |
| 🟢 | Nosferatu the Vampyre | `.sna` | Restores to the main menu (`nosferat.sna`) |
| 🟢 | Oracle's Cave | `.sna` | Snapshot reaches quest selection and remains stable (`oracle.sna`) |
| 🟢 | Pac-Land | `.sna` | Snapshot reaches the high-score screen and remains stable (`Pacland.sna`) |
| 🟢 | Paperboy | `.sna` | Snapshot reaches the high-score/start screen and remains stable (`Paperboy.sna`) |
| 🟢 | Paws | `.sna` | Stock 48K restores the title. Selecting keyboard and a level starts the opening playfield with the score, stamina and life counters visible (`paws.sna`) |
| 🟢 | Pentagram | `.sna` | Keyboard selection and start reach isometric woodland gameplay (`pentgram.sna`) |
| 🟠 | Ping Pong | `.sna` | Stock 48K restores the one-player selector and reaches the court's level selector; a rally was not verified (`pingpong.sna`) |
| 🟢 | Platoon | `.sna` | Cursor controls start the first jungle stage; the run reaches soldier selection with a score of 1,500 (`platoon.sna`) |
| 🟢 | Pyjamarama | `.sna` | Enter starts the game after the control screen; the opening staircase room runs in stock 48K (`pyjamara.sna`) |
| 🟢 | Quazatron | `.sna` | Keyboard selection and start reach the opening isometric city and move the droid (`quazatrn.sna`) |
| 🟢 | Rainbow Islands | `.z80` | Snapshot reaches the complete title screen and remains stable |
| 🟢 | Rambo | `.sna` | Snapshot reaches the high-score/title screen and remains stable (`rambo.sna`) |
| 🟢 | Rasputin | `.sna` | Stock 48K restores the control menu and enters the isometric playfield (`Rasputin.sna`) |
| 🟢 | Red Hawk | `.sna` | Snapshot reaches active gameplay and remains stable (`redhawk.sna`) |
| 🟠 | Super Stock Car | `.sna` | Stock 48K restores the title and advances to car selection; a race was not verified (`sstcars.sna`) |
| 🟢 | Target Renegade (Hit Squad filenames) | `.sna`, `.z80` | Both 128K snapshots reach the title/high-score screen and remain stable; the converted SNA also passes exact representable-state round-trip validation; menu-level checks confirm Sinclair 1 responds to keys 1-5 and Sinclair 2 to keys 6-0 |
| 🟢 | Rentakill Rita | `.z80` | Stock 48K restores the control menu and opens the first isometric room (`Rentakill Rita.z80`) |
| 🟢 | Robocop | `.z80` | 128K snapshot loads and executes (`Robocop_1988_Ocean_a_128K.z80`) |
| 🟢 | Robocop 3 | `.z80` | Snapshot reaches active gameplay and remains stable |
| 🟠 | The Rocky Horror Show | `.sna` | The stock 48K snapshot advances from the Time Warp sequence to the Brad/Janet selector. Mansion gameplay was not confirmed (`rockyhs.sna`) |
| 🟢 | Rockford | `.sna` | Snapshot reaches the control menu and remains stable |
| 🟢 | Roller Coaster | `.sna` | Snapshot reaches the title/start screen and remains stable |
| 🟢 | Sabrina | `.sna` | Snapshot reaches the illustrated title screen and remains stable |
| 🟢 | Scorias | `.z80` | Snapshot reaches the preview/title screen and remains stable |
| 🟢 | Sex Simulator 1 | `.sna` | Snapshot reaches its menu and remains stable |
| 🟢 | Silent Service | `.z80` | The 48K snapshot enters torpedo practice. Engine orders change the indicated speed as on the tape (`sservice.z80`) |
| 🟢 | Silk Worm | `.sna` | The 48K snapshot accepts Kempston selection, movement and fire in Wave 1 (`silkworm.sna`) |
| 🟢 | Sirwood (intro) | `.z80` | Restores the animated 128K introduction. The title sequence repeats; this is not a playable chapter (`sirwood0.z80`) |
| 🟢 | Sirwood (Parts I–III) | `.z80` | Each 128K snapshot enters its own playable area without enabling the trainer: forest, cavern and castle respectively. Checked movement in all three (`sirwood1.z80`, `sirwood2.z80`, `sirwood3.z80`) |
| 🟢 | Skool Daze | `.sna`, `.z80` | Both snapshots reach the active demonstration screen and remain stable for 2,000 frames |
| 🟢 | Space Harrier | `.sna`, `.z80` | Both snapshots reach the title screen and remain stable |
| 🟢 | Spy Hunter | `.sna` | Both snapshots reach the start and control menu (`spyhunt.sna`, `spyhuntr.sna`) |
| 🟢 | Spy vs. Spy | `.sna` | Both snapshots run the animated split-screen demonstration (`Spy vs Spy.sna`, `spyvspy.sna`) |
| 🟢 | Spy vs. Spy II: The Island Caper | `.z80` | Restores to the animated split-screen options screen (`spyvspy2.z80`) |
| 🟢 | StarBlade | `.z80` | Stock 48K restores the controls and reaches the opening playfield (`STARBLAD.Z80`) |
| 🟢 | Starglider | `.sna` | Snapshot reaches the control menu and remains stable |
| 🟢 | Star Firebirds | `.z80` | Stock 48K restores the menu and starts the shooting stage (`STARFIRB.Z80`) |
| 🟢 | Star Wars | `.sna` | Snapshot reaches the complete title screen and remains stable |
| 🟠 | Starstrike II (existing snapshot) | `.sna` | Loads into the cockpit, but part of the display corrupts during the attract sequence and remains corrupt in the start menus in stock 48K and original 128K. A second emulator reproduces the attract-screen corruption from the same file. Use the original tape or the snapshot captured from it (`Starstrike II.sna`) |
| 🟢 | Starstrike II (captured from the verified tape) | `.sna` | A 48K snapshot captured after the original TZX ends. Loaded in stock 48K and original 128K through a clean attract sequence, star-system and target selection, and combat with scoring (`Starstrike II (from verified tape).sna`) |
| 🟢 | Stop the Express | `.sna` | Both snapshots run the animated train and control prompt (`express.sna`, `stop_the.sna`) |
| 🟠 | Stormbringer (128K) | `.z80` | Original 128K restores into the live game code and settles on the controls menu after the initially garbled display. Play past that menu was not confirmed (`Stormbringer 128.z80`) |
| 🟠 | Stormbringer (48K) | `.sna` | Stock 48K restores to BASIC. Running the resident program reaches the Stormbringer controls menu; gameplay remains unverified (`Stormbringer.sna`) |
| 🟢 | Stormlord | `.sna` | Restores to the illustrated title sequence (`stormlor.sna`) |
| 🟢 | Stormlord II: Deliverance | `.sna` | Both snapshots reach the full title and control prompt after declining or dismissing their trainer prompts with `N` (`storml2.sna`, `storl2-2.sna`) |
| 🟢 | Strange Loop | `.z80` | Restores to the illustrated title screen (`Strangeloop.z80`) |
| 🟠 | Streaker | `.z80` | Stock 48K restores the title and accepts input; play beyond setup was not confirmed (`Streaker.z80`) |
| 🟢 | Street Hawk (shawk) | `.sna` | Stock 48K restores the control menu and starts street gameplay with oncoming traffic (`shawk.sna`) |
| 🟢 | Strip Poker | `.sna` | Restores to the card table and betting prompt (`Strip Poker.sna`) |
| 🟢 | Stunt Car Racer | `.z80` | Restores to the 128K title and Space prompt (`Stunt Car Racer.z80`) |
| 🟢 | Super Soccer (ssoccer) | `.sna` | Stock 48K restores the team and options menu and starts a match with an advancing clock (`ssoccer.sna`) |
| 🟠 | Super Soccer (Z80) | `.z80` | Stock 48K restores the animated intro; a match was not confirmed from this snapshot (`super soccer.z80`) |
| 🟢 | Super Star Trek | `.sna` | Restores to the German title; `J` advances to the opening briefing and instructions prompt |
| 🟢 | The Great Escape | `.sna`, `.z80` | Both snapshots reach the control-selection screen and remain stable |
| 🟢 | The Thompson Twins | `.sna` | Snapshot reaches active gameplay and remains stable (`ttwins.sna`) |
| 🟢 | The Way of the Exploding Fist | `.sna` | Snapshot reaches active gameplay and remains stable (`fist.sna`) |
| 🟢 | TT Racer | `.sna` | Stock 48K restores the title and enters the motorcycle track view (`TT Racer.sna`) |
| 🟢 | Universal Hero | `.sna` | Snapshot reaches active gameplay and remains stable for 2,000 frames (`unihero.sna`) |
| 🟢 | Uridium / Uridium Plus | `.sna`, `.z80` | Both snapshots reach stable title/game screens (`Uridium.sna`, `uridplus.z80`) |
| 🟢 | V | `.sna` | Snapshot reaches the control-selection menu and remains stable for 2,000 frames (`v.sna`) |
| 🟢 | Virus | `.sna` | Snapshot reaches the title/input prompt and remains stable for 2,000 frames (`virus.sna`) |
| 🟢 | Vixen | `.sna` | Snapshot reaches the control-selection menu and remains stable for 2,000 frames (`vixen.sna`) |
| 🟢 | Wanted! Monty Mole | `.sna` | Snapshot reaches the complete title screen and remains stable |
| 🟢 | Who Dares Wins | `.sna` | Snapshot reaches active gameplay and remains stable (`who_dare.sna`) |
| 🟢 | Wild West Hero | `.sna` | Stock 48K accepts keyboard and one-player selection and reaches the live arena (`wild.sna`) |
| 🟠 | Wild West Hero | `.z80` | Restores to the title and player-selection screen; a playable round was not confirmed (`wildwest.z80`) |
| 🟢 | Wizball | `.z80` | Restores to the options screen; selecting Kempston and pressing Fire reaches the in-game playfield (`wizball.z80`) |
| 🟢 | Xenon | `.z80` | Snapshot reaches the control-selection screen and remains stable |
| 🟢 | Xevious | `.sna` | Snapshot reaches the high-score/title screen and remains stable |
| 🟢 | Yie Ar Kung-Fu | `.sna` | Stock 48K one-player start reaches the Buchu fight (`yie-ar.sna`) |
| 🟢 | Yie Ar Kung-Fu II | `.sna` | Stock 48K accepts controller and player selection and reaches the first fight (`yie-ar-2.sna`) |
| 🟠 | Yogi Bear | `.z80` | Restores to the animated title and control selector. Gameplay remains unverified (`Yogi Bear.z80`) |

## Demos And Music

| Status | Title / release | Format | Verified checkpoint and notes |
| :---: | --- | --- | --- |
| 🟢 | [AY 3 Demo (Trash Soft)](https://worldofspectrum.net/item/0007260/) | `.z80` | On original 128K, Space advances from the animated analyzer to the channel display and scroller. `1`–`9` select tunes, Space silences playback, and Spectrum Break + Symbol Shift exits to BASIC. Frame stepping and 1 ms and 8 ms slices produced identical video, timestamped AY writes and unclipped PCM over 18,000 frames covering both screens and all nine tune selections |
| 🟢 | [AY 3-8910 Demo (John Dalthon)](https://worldofspectrum.net/item/0007259/) | `.z80` | On original 128K, `1`–`9`, `0`, `A` and `B` select different music while the Part Two artwork and scroller stay on screen. Frame stepping and 1 ms and 8 ms slices produced identical video, timestamped AY writes and unclipped PCM over 18,000 unattended frames and 9,000 frames with tune changes |
| 🟢 | [Border Demo (Busy)](https://busy.speccy.cz/tvorba/bordemo.htm) | `.tap` | Normal Load Tape uses the ROM-driven BASIC path in stock 48K. The opening stripes match forced ROM playback pixel for pixel. Verified the later moving stripes, shutter, rainbow and paper expansion, then the technical notes, ending and return to the opener. From the same startup with equal T-state budgets, frame stepping and 1 ms and 8 ms slices produced identical raster frames and timestamped ULA border writes over 19,565 frames |
| 🟢 | [Iron Maiden (SSC)](https://worldofspectrum.net/item/0007488/) | `.sna`, `.z80` | `P` opens the silent picture and scroller; `Space` starts the picture sequence with beeper audio. Verified with `ironmaid (SSC).sna` in 48K and the archived `.z80` in original 128K. For each snapshot, frame stepping and 1 ms and 8 ms slices produced identical frames and unclipped PCM |
| 🟢 | Judgement Day 3 (Pentagram) | `.z80` | The snapshot restores as original 128K. Press Space to advance from the animated credits through the chart pages and back to the first chart. The animated title and scrolling commentary render throughout. Frame stepping and 1 ms and 8 ms slices with frame-aligned input produced identical raster frames and unclipped AY audio over 12,650 frames |
| 🟢 | [Just For Fun (Jacek Michalak / Cat-Man)](https://worldofspectrum.net/item/0007497/) | `.sna` | Space opens an upside-down prompt. Press `Ctrl+Shift+A` (Spectrum Caps Shift + Symbol Shift + A) to start the automatic graphics sequence. Stock 48K is silent; select 128K before loading `justfun.sna` to hear the AY soundtrack while retaining 48K timing. Frame stepping and 1 ms and 8 ms slices matched video and audio timing over 9,000 stock 48K frames and 18,000 frames with AY |
| 🟢 | [Overscan (Busy)](https://busy.speccy.cz/tvorba/overscan.htm) | `.tap` | Press Enter to reach the animated stripes across the picture and border in stock 48K, 48K with Melodik-compatible AY enabled for diagnostic testing, and original 128K. AY is needed for music, not for the raster effect |
| 🟢 | Rent | `.sna` | In stock 48K, the street scene and title stay static while the beeper soundtrack loops. Frame stepping and 1 ms and 8 ms slices produced identical video, beeper edge timing and unclipped PCM over 18,000 frames (`rent.sna`) |
| 🟢 | Spectrum Video Stress (48K and 128K) | `.sna` | Both snapshots restore in their matching stock models. The IRQ and pass counters advance and the pixel pattern changes between captures at 750 and 1,500 frames (`SpectrumVideoStress_48K.sna`, `SpectrumVideoStress_128K.sna`). This checks the diagnostic workload, not Windows presentation FPS. |
| 🟢 | Strip | `.sna` | In stock 48K, keys `1`–`3` select display settings and `4`/`5` trigger visual effects. Frame stepping and 1 ms and 8 ms slices produced identical video and silent PCM over 9,000 frames including key presses (`strip_d.sna`) |
| 🟢 | The Beeper Demo (Mister Beep) | `.tap` | All ten parts load in stock 48K, including the digital part and the automatic finale. At each music prompt, stop the tape with `F5`, press `M` to play, then silence the music and press `Q` followed by `F5` to load the next part. Leaving the tape running can skip the next record. From matching checkpoints, about five seconds per part produced identical beeper edges and unclipped PCM with frame stepping and 1 ms and 8 ms slices. The tape ends cleanly |
| 🟢 | [Waiter, Waiter (Coolguys)](https://worldofspectrum.net/item/0007841/) | `.sna` | In stock 48K, the comic stays on screen while the text loops with beeper music. Space pauses and resumes; `0` fast-forwards and `1` reverses. Verified the wrap at normal speed after using fast-forward to reach the final lines. Frame stepping and 1 ms and 8 ms slices matched pixel for pixel, with identical beeper edge timing and unclipped PCM over 18,000 frames including scroll controls |
| 🟢 | [Wicked (Cat-Man)](https://worldofspectrum.net/item/0007847/) | `.sna`, `.z80` | In stock 48K, the single ribbon gives way to several animated ribbons after a short beeper passage; the later animation continues silently. `wicked.sna` produced identical raster frames, beeper edge timings and unclipped PCM across frame stepping and 1 ms and 8 ms slices over 18,000 frames. The archived `.z80` matched the visuals and beeper edge count in a 9,000-frame cross-check |
| 🟢 | [Yazz (Alfa Soft)](https://worldofspectrum.net/item/0007858/) | `.z80` | In stock 48K, sampled beeper music loops under the static title. The demo does not scan the keyboard during playback; testing all 40 matrix keys left the output unchanged. Frame stepping and 1 ms and 8 ms slices produced identical video, beeper edge timing and unclipped PCM over 18,000 frames, with no audio sample-clock drift |

## Disk Images

| Status | Title / release | Format | Verified checkpoint and notes |
| :---: | --- | --- | --- |
| 🟢 | Captain Blood (Exxos) | `.dsk` | Loads through the +3 Loader from read-only drive A: and enters gameplay |
| 🟢 | Carrier Command (original) | `.dsk` | Boots through the +3 Loader. The manual-word challenge accepts the correct answer and the Action Game starts at Taksaven. |
| 🟢 | Castle Master (original) | `.dsk` | The +3 Loader reaches the character selector. Choosing the Prince and pressing Enter starts the exterior with responsive movement and turning. |
| 🟢 | Chain Reaction (original) | `.dsk` | Boots through the +3 Loader. The Spectrum +2 control option responds to movement in the timed containment room. |
| 🟢 | Crazy Cars (Titus original) | `.dsk` | Boots on +3 and starts the first race. Acceleration and steering work, and the speed and score counters advance. |
| 🟢 | Dark Side (original release) | `.dsk` | Boots through the +3 Loader from read-only drive A:. Keyboard controls start the Regulus mission and change the player's position and heading (`Dark Side (orig. release).dsk`) |
| 🔴 | DragonNinja (Imagine, single-sample dump) | `.dsk` | The +3 loader repeatedly reads a CRC-error sector, but this dump stores only one sample of it. The protection check leaves a striped screen; use the separate preservation copy (`DragonNinja (Imagine).dsk`) |
| 🟢 | DragonNinja (Imagine, preservation copy) | `.dsk` | [The archived fixed dump](https://explorer.specnext.dev/zxdb/releases/1488/0) includes a second sample of the weak sector. The +3 Loader boots it from read-only drive A:, and keyboard controls start timed first-stage gameplay (`DragonNinja(Fixed).dsk`) |
| 🟢 | Driller (original release) | `.dsk` | Boots through the +3 Loader from read-only drive A:. The original manual-word challenge accepts the correct answer; the Amethyst mission starts and responds to movement (`Driller (OR).dsk`) |
| 🟢 | Firefly | `.dsk` | Boots on +3, passes the music and control screens, and enters combat from the sector map. Ship movement, scrolling, and firing work as on tape; a hit registers on the score. |
| 🟢 | Football Manager | `.dsk` | Boots through the +3 Loader, accepts manager setup, and reaches animated league match highlights |
| 🟢 | Garfield | `.dsk` | Loads through the +3 Loader from read-only drive A: and enters gameplay |
| 🟢 | Gauntlet | `.dsk` | Boots through the +3 Loader from read-only drive A:. Character selection and movement in the opening dungeon were verified |
| 🟢 | Golden Axe (Virgin original, disks 1 and 2) | `.dsk` | Disk 1 boots through the +3 Loader. Finish control and character setup. At `INSERT SIDE B OF GOLDEN AXE DISC`, replace it with Disk 2 in drive A: without resetting, then press a key. Starting one player reaches Stage 1, where movement, attacks, and magic work. Both images were used unmodified in the same session (`Golden Axe (Virgin, OR) s1.dsk`, `Golden Axe (Virgin, OR) s2.dsk`). |
| 🟢 | Into the Eagle's Nest (original release) | `.dsk` | Loads through the +3 Loader from read-only drive A: and enters gameplay |
| 🟢 | The Artist II (Softechnics, +3) | `.dsk` | Boots through the +3 Loader; AMX pointer movement and left-button drawing are verified. Answer `Y` at the AMX prompt, select **Mouse → AMX Mouse** in DERBY, then activate **Extras → AMX MOUSE** in the editor with `M`. Kempston was not tested on this disk (`The Artist 2.dsk`) |
| 🟢 | The Ninja Warriors (Dro Soft, +3) | `.dsk` | Boots through the +3 Loader from read-only drive A: and enters first-mission gameplay with responsive keyboard controls (`The Ninja Warriors (Dro Soft).dsk`) |
| 🟠 | The Secret of Monkey Island (discs 1–3) | `.mgt` | On original 128K with +D, Disc 1 boots through `128 BASIC` and G+DOS `RUN` into playable Part One. Guybrush can enter the SCUMM Bar and continue through LeChuck's cutscene into town. Separately, booting Disc 2 prompts for Disc 3; replacing it with F8 and pressing Enter continues to the title without resetting. Disc 3 also boots independently. The gameplay-triggered swap is still unverified; no compatible checkpoint near the prompt was available |
| 🟢 | Toobin' (+3) | `.dsk` | Boots through the +3 Loader. Press `0` twice to confirm controls and `Q` to start a single-player river run. Paddling with `Z` and `X` changes player position and score compared with an idle run (`Toobin'.dsk`). |
| 🟢 | Total Eclipse (Incentive original) | `.dsk` | Boots through the +3 Loader from read-only drive A:. Keyboard selection and Enter start the 3D mission. The separate manual PDF is reference material, not emulator media (`Total Eclipse (Incentive, OR).dsk`) |

## Replay Images

| Status | Title / file | Format | Verified checkpoint and notes |
| :---: | --- | --- | --- |
| 🟢 | Auf Wiedersehen Monty | `.rzx` | Replay loads and runs through the RZX input path (`aufmonty.rzx`) |
| 🟢 | Call Me Psycho | `.rzx` | The unmodified recording selects the stock 48K ROM, consumes the exact recorded inputs in all 22,195 playable frames, and ends cleanly after skipping the empty trailing entry. The final Spectrum screen matches SkoolKit's independent replay (`Call Me Psycho.rzx`). |
| 🟢 | Chuckie Egg (long replay) | `.rzx` | Replay ran through Level 20 and reached 203,860 points at 62,000 frames. The remaining recording was not played through (`Chuckie Egg (≥4hrs).rzx`) |
| 🟠 | Wake Me Up! (English v2.0) | `.rzx` | Playback reaches an active gameplay scene at 60,000 frames. The recording was still running at that checkpoint; its ending was not checked (`wakemeup.rzx`) |

## Recording New Results

When adding an entry, include the exact release or filename where it matters,
the media format, and the furthest checkpoint actually observed. New media may
be recorded as Grey before validation; promote it to Green, Orange, or Red only
from a reproducible result. Record unusual requirements such as machine mode,
manual tape resume, protected loading, or a known limitation.
For Windows tape cold loads, record the **Instant tape loading** setting as
On, Off, or both, and note any difference in gameplay or tape stops. "Off"
means DERBY's normal loading policy, which may still accelerate a tape.
Report which setting was tested if the other was not. A side change is not
an instant-load test; record it separately.
