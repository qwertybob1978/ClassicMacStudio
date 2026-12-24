# Sound tutorial: arranging a song over eight SIDs

This tutorial takes you from a MIDI file to a song that plays on all voices of a Commodore 64 Ultimate with eight SIDs, using
the Music designer. It ends with a program that plays the song on the machine and shows it as a tracker, with voices kept free
for sound effects if you put the song in a game. The same steps work for the other platforms; only the voice budget differs (see the table in the [user manual](../docs/userManual.md#the-music-designer-sound-editor)).

You need ClassicStudio with the cc65 and VICE paths set (see [installing tools](../docs/installing-tools.md)). To hear the result you
need either a Commodore 64 Ultimate with its SIDs mapped, or VICE started with extra SIDs (step 7). The preview inside the
Music designer plays all voices without any of them.

![The Music designer on a Commodore 64 project](images/music-designer-c64.png)

The same song arranged over eight SIDs (Neon Horizon, pattern 3): the *SIDs* box says 8, the channel headers show the SID and voice of every track (`SID 1.1` to `SID 5.3`), and the mixer lists 18 music voices and the six effect voices.

![The Music designer with eight SIDs](images/music-designer-8sid.png)

## 1. Create the tutorial project

Choose *Help > Create SID music tutorial project* and pick a song from the submenu:

* **Grieg: In the Hall of the Mountain King** (Peer Gynt, Op. 46 No. 4, public domain, Mutopia Project),
* **Bach: Prelude No. 1 in C** (BWV 846, public domain, Mutopia Project),
* **Neon Horizon**, an original piece for ClassicStudio (CC0): a rhythmic 93-second song in A minor with a bass pulse, an arpeggio,
  chord stabs, a pad, two themes with their own melodies, a counter melody, a rising bridge and an outro.
  `scripts/music/make-neon-horizon.py` writes the notes, so you can read and change the composition.

*Original synthesizer songs*, in the menu and in each machine's submenu, starts the project with one of nine longer songs
([list](userManual.md#original-synthesizer-songs)).

The submenus *For an Amiga 500* and *For an Amiga 1200* make a four-channel **MOD tracker** project (see the
[user manual](userManual.md)); the steps below follow the SID machines.

The submenu *For an MS-DOS PC* makes a 12-track **DOS tracker** project (see
[DOS tracker player](userManual.md#dos-tracker-player-ms-dos-sound-project)).

The songs at the top of the menu make a **Commodore 64 Ultimate** project (8 SIDs, which this tutorial follows). The submenus
*For a Commodore 128, 80 columns* and *For a Commodore 64* make the same project with the song arranged for the three voices of
one SID.

The IDE creates `sound-tutorial-<machine>-<song>` in *Documents\ClassicStudio Projects* (a number is added when the folder
exists) and opens it. It is a **sound project**, not a game: only the Code and Sound tabs are shown.

| File | What it is |
|---|---|
| `assets/sound/song.cmsound` | the song you picked, which the program plays and the Music designer opens |
| `docs/songs/*.cmsound` | the other two songs; double-click one in the Project explorer to open it (they are kept outside `assets/` because the IDE loads every asset of `assets/` and the last one would replace the program's song) |
| `src/main.c` | the on-screen tracker |
| `src/sid_player.s` | the player, run from the interrupt |
| `src/song.inc`, `src/song_info.h` | the song as the player reads it, regenerated from `song.cmsound` at every build; do not edit them |

All songs are imported from the bundled examples; nothing is downloaded. `docs/SOUND-TUTORIAL.md` inside the project is a short
reminder of this page. The same project is also in the new-project wizard as the template **SID tracker player (sound project)**.

Press *Build and Run* to see and hear it:

![The tracker on a Commodore 128 in 80 columns](images/sid-tracker-c128-80.png)

![The tracker on a Commodore 64](images/sid-tracker-c64.png)

| Key | Action |
|---|---|
| SPACE | pause and resume |
| R | restart the song |
| + and - | next and previous entry of the order list |
| cursor left and right | show other voices (songs with more voices than fit on screen) |
| 1 to 7 | mute or unmute a shown voice |
| Q | quit |

The music comes first: the player runs in the interrupt, releases each voice two frames before its next note (a "hard restart",
which real SIDs need to start notes evenly) and uses its own tuning on NTSC machines. The screen is drawn in the time that is
left, so it may lag behind the sound for a moment.

## 2. Open the song and read the voice budget

Double-click `assets/sound/song.cmsound` (or any other `.cmsound` of the project). In the *Voices* group of the ribbon:

* **SIDs** is 8. Choose 1, 2 or 4 to hear how the same song is thinned out.
* **Reserve effect voices** is ticked. A game needs voices for shots, jumps and menu clicks, so the budget keeps them free
  instead of letting the tune take every voice.
* The text under the SIDs box gives the budget: for 8 SIDs, **18 music voices (six SIDs) and 6 effect voices (the last two SIDs)**.
  With 4 SIDs it is 9 + 3, with 2 SIDs 4 music + 1 stealable + 1 effect, with 1 SID 2 music + 1 stealable. Hover over the text
  for the SID addresses: `$D400, $D420, $D480, $D4A0, $D500, $D520, $D580, $D5A0`.
* The *Headroom* bar shows how loud the tune is with all faders as they are. 100 percent is full scale; the effect voices keep
  the rest. If it is in the red, lower a fader or press **Balance**.

## 3. Understand the mixer

Every channel has a strip in the mixer. Under the fader a **SID** box says which chip plays the track: *Auto* follows the
budget (three tracks per SID in order), or pick a SID yourself, for example to give the bass its own chip so that its filter
does not affect the lead. Tracks on the same SID share that SID's filter and volume register, which is why a sound that
needs a filter should have a SID to itself.

Buttons in the *Voices* group:

* **All voices** makes every voice of the chip a track.
* **Arrange** adds bass, arpeggio, echo and percussion tracks around track 1 (the lead is kept). Use it on a song that has only a
  melody and a bass.
* **Balance** resets faders and SID assignment to the budget's defaults. Use it after experiments.

## 4. Import your own song

*Import* in the *File* group reads a MIDI file (`.mid`) or a ProTracker module (`.mod`). Select the SID count **before** you import so
the arranger knows the budget; then the import spreads the tracks over the voices and the *Arrange* step fills up the rest.
The *Example* list in the *Preview* group offers the bundled songs (the three CityXen modules, Bach, Grieg and two CC0 pieces from
OpenGameArt) for a quick start.

**Only import music you may use.** A song such as *Axel F* is still under copyright, so a copy of it must not be shared or put
in a repository. For your own private use you can import any MIDI file you have; the IDE does not copy it anywhere. For a game
you publish, use one of these sources:

* the [Mutopia Project](https://www.mutopiaproject.org/) (public-domain classical scores with MIDI files; check the licence on
  each piece page),
* [OpenGameArt](https://opengameart.org/) (filter on CC0 or credit the author as the licence says),
* the [CityXen mods](https://github.com/cityxen/mods) for C64-style modules (credit CityXen),
* your own compositions.

Record the licence of anything you add; the bundled examples are listed in `MUSIC-EXAMPLES-LICENSES.md`.

## 5. Edit and preview

* Press **Play** for the preview; it plays all voices of the chip model.
* Click a note in the piano roll to change its pitch or length. Use the instrument list to change the waveform, the ADSR
  envelope and the pulse width of a track.
* A SID plays three voices, so an 18-voice song uses six SIDs for the music and keeps the last two for effects. The status
  line reports when an edit exceeds the budget.

## 6. Hear your changes

Save the song in the Sound tab and *Build and Run* again: the build writes `src/song.inc` from `assets/sound/song.cmsound`. The
player plays these effects: arpeggio, slide up and down, position jump, master volume, pattern break, speed, pulse delta,
retrigger and note cut.

To use the song **in a game**, copy it to the game's `assets/sound`, choose *Game sound* export and build the game. Sound effects
of the game use the reserved voices, so they play on top of the tune. For a stand-alone player without a screen, use the
*SidPlayer* export; a `.sid` file can be written for up to two SIDs only (the PSID format).

## 7. Hear it on VICE or on the device

**VICE.** Start the C64 emulator with seven extra SIDs, for example:
`x64sc -sidextra 7 -sid2address 0xd420 -sid3address 0xd480 -sid4address 0xd4a0 -sid5address 0xd500 -sid6address 0xd520 -sid7address 0xd580 -sid8address 0xd5a0 game.prg`.
VICE has no mixing for eight chips on every build; if your build is limited to fewer extra SIDs, export with 4 SIDs.

**Commodore 64 Ultimate.** In the Ultimate menu map the UltiSID chips to the addresses above (the UltiSID address editor; for 8 SIDs
split the range on A7 and A8). The [platform specification](platform-specs/c64-ultimate.md) lists the settings and
[the hardware checklist](../docs/hardware-checklist-c64u.md) lists what still needs to be verified on a real device.

### A reference to listen to: The Tuneful Eight

*The Tuneful Eight (Ultimate Edition)* is a C64 demo by The Tuneful Eight (Evoke 2019; code by Sokrates, music by LMan and others) that
plays on eight SIDs. It is the reference for what a Commodore 64 Ultimate with eight UltiSIDs sounds like. It is copyrighted scene
work with no licence to redistribute it, so ClassicStudio does **not** bundle it and cannot import it (it is a compiled program, not
a MIDI or module file). *Help > Create SID music tutorial project > The Tuneful Eight...* opens its page on
[CSDb](https://csdb.dk/release/?id=182735); download `u64_124.zip` there (the firmware package that contains the demo and a
configuration file for the Ultimate). According to the readme on that page, load the `.cfg` file on the device first (it maps the
eight SIDs and sets the audio mixer), then load and run the `.prg`. Use it to compare your own song with the address map and
mixer settings that the device needs.

## 8. When something sounds wrong

| Symptom | Cause and fix |
|---|---|
| Only the first three voices play | The SID count in the song is 1, or the machine is a C64 or C128 (one SID). On the Ultimate set **SIDs** to 8, save and rebuild. |
| Distorted or clipping sound | The headroom bar is over 100 percent. Press **Balance** or lower the loudest faders. |
| Effects cut the tune (in a game) | **Reserve effect voices** is off. Tick it and re-export. |
| Silence on the device | The SIDs are not mapped at the addresses above, or the volume of the UltiSID mixer is down. |
| The song is thin on 1 SID | That is the budget: a single SID has 2 music voices. Use **Arrange** and 4 or 8 SIDs for a full arrangement. |

## Where to go next

* The [user manual](../docs/userManual.md#the-music-designer-sound-editor) describes every Music designer control.
* The [Commodore 64 Ultimate platform document](platforms/commodore-64.md#commodore-64-ultimate) covers the device.
* The [developer manual](../docs/developerManual.md) describes the `.cmsound` format (version 3), `VoiceBudgets` and `MusicArranger`.
