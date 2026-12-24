# Oric Atmos and Telestrat

ClassicStudio builds C programs for the Oric with cc65 into a `.tap` tape file. This is the text stage: character
programs, the text editions of the portable games and, on the Telestrat, the spreadsheet. No HIRES graphics or sound.

The Atmos has tape only: games do not save options there, and the spreadsheet is not offered. There is no Oric disk
image export.

## Tutorial: build a game

1. Install `cc65` with the [tool installer](../installing-tools.md), or set `CC65_HOME`.
2. **File > New**, choose **Oric Atmos and Telestrat**, then a game.
3. **Build** writes `build/<name>.tap`.
4. To run it, install [Oricutron](https://github.com/pete-gordon/oricutron) yourself (set `ORICUTRON` or use
   `.local-tools/oricutron`); **Build & Run** then starts it with the tape. The tool installer does not download it.

## Checked and not checked

Every offered template builds. **No Oric program has been run**: the Oricutron download site was not reachable when
this support was written, so the runner arguments are untested.
