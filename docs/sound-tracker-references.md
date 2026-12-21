# Sound tracker: references, design and verification

The Sound tab is one chip-neutral tracker. A song stores shared instrument fields (waveform, ADSR, pulse width) and optional per-chip
blocks (SID, OPL2/OPL3, Paula, AY, speaker, Mac snd). Effects are per row; a sequencer turns patterns into 50/60 Hz ticks; chip synths
render those ticks; exporters and player routines write the same data for real hardware.

## How the references were used

No third-party tracker or player source was copied or vendored. The formats and behaviours below were implemented from public
documentation and from the author's knowledge of these tools; the web was not fetched during this pass, so treat the list as
the intended reading list and check the exact figures against it when tightening accuracy. PCem's GPL sources were read for facts only
(sound card internal names, OPL 4-op connection modes, OPL rate/KSL tables, in `.local-tools/pcem/src`); nothing was copied.

| Topic | Reference | Licence / note |
|---|---|---|
| SID registers, ADSR rate periods, the rate-counter delay bug, filter | MOS 6581/8580 data sheets, reSID documentation (Dag Lem) | GPL code, only facts used |
| SID tracker architecture (wave/pulse/filter tables, orderlist, patterns) | GoatTracker 2 manual, SID-Wizard manual | GPL; formats only, no code |
| PSID file header | PSID format specification (HVSC) | public spec |
| Chip-neutral tracker, per-chip instrument types | Furnace manual, DefleMask manual | GPL / proprietary; concepts only |
| MOD/XM effect numbering | ProTracker / FastTracker 2 / MilkyTracker documentation | public formats |
| OPL operators, registers, waveforms, KSL | Yamaha YM3812/YMF262 application manuals, AdLib programming guide, AdLib Tracker II / RAD / IMF / DRO format notes | public docs |
| OPL timings and 4-op modes | PCem `sound_dbopl.cc` / `dosbox/dbopl.cpp` (GPL, facts only) | |
| Paula | Amiga Hardware Reference Manual (period = 3546895 / rate), ProTracker period tables | |
| AY-3-8910 / YM2149 | General Instrument data sheet, Mockingboard docs | |
| PCem sound card names | `.local-tools/pcem/src/sound.c` | GPL, facts only |

## Per-chip models and what is approximate

* SID: 24-bit phase accumulator, 23-bit noise LFSR, ring/sync, cycle-stepped ADSR with the documented rate periods and
  exponential decay table (the delay bug appears naturally), Chamberlin state-variable filter. Combined waveforms are the AND of the parts;
  the 6581/8580 filter curves are rough approximations; per-voice volume is the master volume (max of sounding voices) as on hardware.
* OPL: operator phase modulation, feedback, 8 waveforms (7 is approximate), dB envelopes with rate halving per step, TL, a simple KSL,
  tremolo/vibrato LFOs, F-number/block quantised pitch, 2-op and all four 4-op algorithms (FM-FM, AM-FM, FM-AM, AM-AM as in dbopl).
* Paula: period-driven nearest-sample DMA playback with loops, 3546895 Hz PAL clock, no filter.
* AY: period counters, 17-bit noise (shared), shared envelope with all 16 shapes, 3 dB volume steps.
* Speaker / Mac square: 1-bit pitch, optional arpeggio table and duty; Mac sampled voices play the imported sample.

## Instrument conversion (lossy, documented)

`SoundInstrumentConversion.Convert(from, to)` goes source block -> neutral (waveform, ADSR ms, sustain 0..15, pulse width) -> target block.
Lost: SID wave/pulse/filter tables, ring/sync, filter routing; OPL operator detail, 4-op; Paula samples (a one-cycle waveform is synthesised
instead); AY envelope. The Sound tab button "Convert instruments" applies it to every instrument.

## Effects

Numbered after ProTracker where possible: 0 arpeggio, 1/2 slides (1/16 semitone per tick), 3 tone portamento, 4 vibrato, A volume slide,
B jump, C volume, D break, F speed (<20h) / tempo (>=20h); extended: 10 pulse slide, 11 filter sweep, 12 retrigger, 13 note cut,
14 set filter cutoff, 15 set pulse. `SoundFx.ForChip` lists what each chip's player implements.

## Players and exports

* C64: `Players/c64sid.s` (ca65, original) + generated `song.inc`; `SoundTrackerExporters.BuildSid` assembles `.prg` and a PSID `.sid`.
  Supported: notes, instruments (ADSR, 2-step wave table, first pulse step, ring/sync), effects 0,1,2,B,C,D,F,10,12,13, static filter.
  Not played (reported in `export-notes.txt`): tempo commands, portamento 3, vibrato, volume slide, filter tables, long wave tables.
* DOS OPL: IMF-style stream `song.imf` + `song.h` + `dosopl.c` (Open Watcom, 700 Hz PIT). 4-op voices export as 2-op.
* Amiga: `BuildTrackerMod` writes patterns, order list, effects, speed and Paula samples (loop, volume, finetune).
* Existing exporters (PSG, speaker, snd) are unchanged.

## Sound card selection

`SoundCardConfig` maps catalogue ids to PCem machine keys (`sndcard`, `gus`, `gameblaster`, `ssi2001`; names checked against `sound.c`),
DOSBox-X `[sblaster]/[gus]/[midi]`, and VICE `-sidengine/-sidmodel`. `EmulatorRunRequest.SoundCardId` carries the choice;
the Sound tab stores it in the song (`SoundCardId`) and exposes `MainWindow.SelectedSoundCardId` for the launch code.

## Verification record

* Unit tests: render determinism (SHA-256 of PCM), tuning by zero-crossing (SID, AY, speaker, Mac, OPL, Paula), ADSR, filter, tables,
  OPL algorithms, sequencer effects, conversion, WAV import, config writers.
* Live: the SID player exported by the tool was assembled with ca65/ld65, run as a `.prg` in VICE x64sc and as a `.sid` in vsid with the
  WAV sound device; Goertzel analysis of the recordings showed the expected 110 Hz bass and 440 Hz lead.
* Not verified live: the DOS OPL player (Open Watcom is not installed here, so `dosopl.c` is uncompiled), Paula/MOD in WinUAE, Mac snd,
  AppleWin AY, PCem/DOSBox-X sound card switches (config text only is tested).
