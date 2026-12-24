# Amiga MOD tracker: play, edit and rebuild a tune

In this tutorial you run a ProTracker-style player on an Amiga 500, change the tune in the Sound tab and hear the change.
The finished project is [amiga-mod-tracker](../samples/amiga-mod-tracker/amiga-mod-tracker.cmideproj).

You need amiga-gcc in WSL, WinUAE and a Kickstart ROM you are licensed to use. See the
[Amiga guide](../../docs/platforms/amiga.md). For the sound check, turn your speakers on.

## 1. Get the project

Choose one:

- In the IDE: *File > New Project*, Amiga 500, software type *Desktop*, template **Music tutorial: MOD tracker**, then pick
  a song. This also works in an installed copy of ClassicStudio.
- From the repository: open `tutorial/samples/amiga-mod-tracker/amiga-mod-tracker.cmideproj` with *File > Open*. Copy the
  folder first if you want to keep the original.

For an Amiga 1200, pick the Amiga 1200 in the wizard instead.

## 2. Build and run

Press *Build and Run*. An Amiga 500 boots from floppy, so allow about a minute before the tracker appears.

![The MOD tracker on an Amiga 500](../../docs/images/mod-tracker-amiga.png)

The screen shows the current pattern (one column per Paula channel), and a waveform and level meter for each channel.

| Key | Action |
| --- | --- |
| SPACE | Pause or continue |
| R | Restart the song |
| + and - | Next or previous position in the order list |
| 1 to 4 | Mute a channel |
| S | Choose another song (the modules in `build/songs/`) |
| Q or ESC | Quit |

Mute three channels to hear what the fourth plays on its own.

## 3. Change the tune

1. Open `assets/sound/song.cmsound` from the Project pane, or select the Sound tab.
2. The grid has one column per channel. A cell holds a note, an instrument, a volume and an effect with its parameter.
3. Turn **Entry** on in the **Music** ribbon tab and type notes with the piano keys. Turn it off again to only listen.
4. Try an effect on a long note: `4` with parameter `43` adds vibrato, `A` with `04` fades the volume down.
5. Press **Play** (or **Pattern** for the selected pattern only), then save.

The order list above the grid sets which patterns play and in what sequence.

## 4. Change an instrument

Instruments are Paula samples. In the Instruments pane, import a WAV or raw sample and set its loop, volume and
finetune. A looped sample sustains; a sample without a loop plays once, which suits drums. Samples use chip memory, so
keep them short on an Amiga 500.

## 5. Build again

*Build and Run* writes `src/song_data.h` from the song and compiles the player. Do not edit that header: the next build
replaces it.

The editor's preview does not sound the E effects or tremolo. Listen to those in WinUAE or on an Amiga.

## 6. Use your own module

In the Sound tab's *Song* group choose **Import** and open a `.mod` with four channels. Order, patterns, samples and
effect commands are kept. Only use modules you have the right to use.

## How the program is built

- `src/main.c` draws the screen and reads the keyboard.
- `src/modplayer.c` plays the module from a CIA timer interrupt, so drawing never delays the music. You can use it in
  your own program together with `modplayer.h`.
- `src/song_data.h` is the module as a C array, generated from the song.

The player handles effects 0 to 7, 9 to D, F, and E0, E1, E2, E6, E9 and EA to EE.
