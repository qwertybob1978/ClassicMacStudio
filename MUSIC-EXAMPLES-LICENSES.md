# Music example licences

The example songs bundled with the Sound tab (`src/ClassicMacIde.Core/Sound/Examples/`, listed in `SoundExamples`) are third-party
works. Each licence below was read from the source page or repository named here; the files are unmodified downloads and are only
ever parsed as data by the MOD/MIDI importers.

| File | Title | Author | Source | Licence |
| --- | --- | --- | --- | --- |
| `deadline-returns.mod` | Deadline Returns | CityXen (CXN) | https://github.com/cityxen/mods (`mod.deadline_returns.mod`) | "You may use these MODS freely, but please credit CityXen (CXN)." (stated in the repository README; no formal licence file) |
| `helmet-guy.mod` | Helmet Guy | CityXen (CXN) | https://github.com/cityxen/mods (`mod.helmetguy3.mod`) | same grant: free use with credit to CityXen (CXN) |
| `covid-19-sux.mod` | COVID-19 Sux! | CityXen (CXN) | https://github.com/cityxen/mods (`mod.covid19-sux.mod`) | same grant: free use with credit to CityXen (CXN) |
| `bach-wtk1-prelude1.mid` | Prelude No. 1 in C major, BWV 846 (Das Wohltemperierte Clavier I) | J. S. Bach, edition by the Mutopia Project | https://sca.uwaterloo.ca/Mutopia/cgibin/piece-info.cgi?id=5 (file from mutopiaproject.org/ftp/BachJS/BWV846/wtk1-prelude1/) | Public Domain (page also carries the Creative Commons "No rights reserved" mark) |
| `grieg-mountain-king.mid` | In the Hall of the Mountain King (Peer Gynt Suite No. 1, Op. 46 No. 4) | Edvard Grieg, piano edition by the Mutopia Project (LilyPond, source: The University Society, 1918) | https://sca.uwaterloo.ca/Mutopia/cgibin/piece-info.cgi?id=1888 (file from mutopiaproject.org/ftp/GriegE/O46/Dans_l_antre_du_roi_de_la_montagne/) | Public Domain (page carries the Creative Commons "No rights reserved" mark) |
| `neon-horizon.mid` | Neon Horizon | ClassicStudio, original composition written note by note by `scripts/music/make-neon-horizon.py` | https://github.com/qwertybob1978/ClassicStudio/blob/main/scripts/music/make-neon-horizon.py | CC0 1.0 (dedicated to the public domain by its author) |
| `rhythmove.mid` | Rhythmove | northivanastan | https://opengameart.org/content/rhythmove | CC0 1.0 |
| `melody-town-theme.mid` | Melody Town Theme | CleytonKauffman | https://opengameart.org/content/midi-town-theme-melody | CC0 1.0 |

The nine original synthesizer songs are not files from elsewhere: their notes are written in
[`SynthSongs.cs`](https://github.com/qwertybob1978/ClassicStudio/blob/main/src/ClassicMacIde.Core/Sound/Songs/SynthSongs.cs),
as original compositions for ClassicStudio, and their samples are synthesised by ClassicStudio's own code. They are dedicated
to the public domain under CC0 1.0, as *Neon Horizon* is.

*O Come, O Come, Emmanuel*, in the same file, arranges the traditional Advent melody *Veni, veni, Emmanuel*, which is in the
public domain. Its chords, counter melody and arrangement were written for ClassicStudio and are CC0 1.0 too.

The titles of the nine originals:

- Chrome Tide
- Glass Orbit
- Arcade Nightline
- Solar Harbor
- Voltage Runner
- Midnight Circuit
- Aurora Gate
- Copper Skyline
- Last Satellite

Credit line for the three CityXen modules: music by CityXen (CXN), https://github.com/cityxen/mods.

Do not add a file here unless its licence can be verified on its source page; list it in `SoundExamples` and in this table.
