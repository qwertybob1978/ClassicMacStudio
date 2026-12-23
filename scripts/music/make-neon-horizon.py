#!/usr/bin/env python3
"""Writes src/ClassicMacIde.Core/Sound/Examples/neon-horizon.mid: an original synth-style piece for ClassicStudio.

The piece is composed here, note by note, and released under CC0 1.0. It is in A minor at 116 bpm: an arpeggio intro,
a theme (A) over Am-F-C-G, a second theme (B) over F-G-Em-Am with a counter melody, a rising bridge over Dm-Em-F-G-E,
the theme again with both melodies and an outro. Percussion is not written (the importer skips channel 10); the pulse comes
from the bass and the off-beat chord stabs and the Music designer's Arrange step adds percussion tracks.
"""
import struct, sys, pathlib

TPQ = 480
S = TPQ // 4            # one sixteenth
BAR = 16 * S
BPM = 116

def vlq(n):
    out = [n & 0x7F]
    n >>= 7
    while n:
        out.append((n & 0x7F) | 0x80)
        n >>= 7
    return bytes(reversed(out))

class Lane:
    def __init__(self, name, channel, program):
        self.name, self.channel, self.program, self.events = name, channel, program, []
    def note(self, tick, pitch, length, vel):
        self.events.append((tick, 1, pitch, vel))
        self.events.append((tick + max(1, length), 0, pitch, 0))
    def track(self, first=False):
        body = b""
        if first:
            body += b"\x00\xFF\x51\x03" + (60_000_000 // BPM).to_bytes(3, "big")
            body += b"\x00\xFF\x58\x04\x04\x02\x18\x08"
        nm = self.name.encode()
        body += b"\x00\xFF\x03" + vlq(len(nm)) + nm
        body += b"\x00" + bytes([0xC0 | self.channel, self.program])
        last = 0
        for tick, on, pitch, vel in sorted(self.events, key=lambda e: (e[0], e[1])):
            body += vlq(tick - last) + bytes([(0x90 if on else 0x80) | self.channel, pitch, vel])
            last = tick
        body += b"\x00\xFF\x2F\x00"
        return b"MTrk" + struct.pack(">I", len(body)) + body

# chords: name -> (bass root, triad above)
CH = {
    "Am": (33, [57, 60, 64]), "F": (29, [53, 57, 60]), "C": (36, [55, 60, 64]), "G": (31, [55, 59, 62]),
    "Dm": (38, [53, 57, 62]), "Em": (28, [55, 59, 64]), "E": (28, [56, 59, 64]),
}
A_CHORDS = ["Am", "F", "C", "G"]
B_CHORDS = ["F", "G", "Em", "Am"]
BRIDGE = ["Dm", "Em", "F", "G"]

# (start sixteenth, pitch, length in sixteenths) per bar
THEME_A = [
    [(0, 76, 6), (6, 74, 2), (8, 72, 4), (12, 69, 4)],
    [(0, 72, 6), (6, 69, 2), (8, 77, 4), (12, 76, 4)],
    [(0, 76, 4), (4, 79, 4), (8, 76, 4), (12, 72, 4)],
    [(0, 74, 6), (6, 71, 2), (8, 74, 4), (12, 79, 4)],
]
THEME_A2 = [
    [(0, 76, 2), (2, 79, 2), (4, 81, 6), (10, 79, 2), (12, 76, 4)],
    [(0, 77, 6), (6, 76, 2), (8, 72, 4), (12, 69, 4)],
    [(0, 72, 2), (2, 76, 2), (4, 79, 6), (10, 76, 2), (12, 79, 4)],
    [(0, 83, 4), (4, 81, 2), (6, 79, 2), (8, 74, 8)],
]
THEME_B = [
    [(0, 81, 4), (4, 77, 2), (6, 81, 2), (8, 84, 6), (14, 81, 2)],
    [(0, 83, 4), (4, 79, 2), (6, 83, 2), (8, 86, 6), (14, 83, 2)],
    [(0, 83, 6), (6, 79, 2), (8, 76, 4), (12, 79, 4)],
    [(0, 81, 8), (8, 76, 4), (12, 81, 4)],
]
BRIDGE_MEL = [
    [(0, 69, 4), (4, 72, 4), (8, 74, 8)],
    [(0, 71, 4), (4, 74, 4), (8, 76, 8)],
    [(0, 72, 4), (4, 77, 4), (8, 81, 8)],
    [(0, 74, 4), (4, 79, 4), (8, 83, 4), (12, 86, 4)],
]
COUNTER = {"Am": (64, 67), "F": (65, 69), "C": (67, 72), "G": (67, 71), "Dm": (65, 69), "Em": (67, 71), "E": (68, 71)}
STAB_STEPS = [3, 6, 11, 14]

bass = Lane("Bass", 0, 38)
arp = Lane("Arpeggio", 1, 81)
pad = Lane("Pad", 2, 89)
lead = Lane("Lead", 3, 80)
counter = Lane("Counter melody", 4, 82)
stab = Lane("Chord stabs", 5, 62)

def bar_start(i): return i * BAR

def put_bass(bar, chord, energetic, variation):
    root = CH[chord][0]
    t = bar_start(bar)
    for step in range(0, 16, 2):
        pitch = root + (12 if (variation and step in (6, 14)) else 0)
        bass.note(t + step * S, pitch, S * 2 - 6, 100 if step % 8 == 0 else 84)
        if energetic and step in (4, 12):
            bass.note(t + (step + 1) * S, root, S - 4, 70)

def put_arp(bar, chord, vel=62):
    tones = CH[chord][1]
    notes = [tones[0] + 12, tones[1] + 12, tones[2] + 12, tones[0] + 24, tones[2] + 12, tones[1] + 12, tones[0] + 12, tones[1] + 12]
    t = bar_start(bar)
    for i in range(16):
        arp.note(t + i * S, notes[i % 8] if i < 8 else notes[(i + 3) % 8], S - 8, vel if i % 4 else vel + 14)

def put_pad(bar, chord, vel=54):
    for p in CH[chord][1]:
        pad.note(bar_start(bar), p, BAR - 20, vel)

def put_melody(lane, bar, items, vel, shift=0):
    for start, pitch, length in items:
        lane.note(bar_start(bar) + start * S, pitch + shift, length * S - 10, vel)

def put_counter(bar, chord):
    a, b = COUNTER[chord]
    counter.note(bar_start(bar), a, 8 * S - 12, 66)
    counter.note(bar_start(bar) + 8 * S, b, 8 * S - 12, 66)

def put_stabs(bar, chord):
    tones = [p + 12 for p in CH[chord][1]]
    for step in STAB_STEPS:
        for p in tones:
            stab.note(bar_start(bar) + step * S, p, S + 4, 66)

bar = 0
# Intro: 4 bars of arpeggio, 4 bars with bass
for i in range(8):
    chord = A_CHORDS[i % 4]
    put_arp(bar, chord, 52 + 2 * i)
    if i >= 4: put_bass(bar, chord, False, False); put_pad(bar, chord, 40)
    bar += 1
# Theme A twice: first with lead, second with the varied lead and the counter melody
for rep in range(2):
    for i in range(4):
        chord = A_CHORDS[i]
        put_bass(bar, chord, rep == 1, rep == 1)
        put_arp(bar, chord)
        put_pad(bar, chord)
        put_stabs(bar, chord)
        put_melody(lead, bar, (THEME_A if rep == 0 else THEME_A2)[i], 96)
        if rep == 1: put_counter(bar, chord)
        bar += 1
# Theme B: two passes, the second an octave higher on the lead and with stabs
for rep in range(2):
    for i in range(4):
        chord = B_CHORDS[i]
        put_bass(bar, chord, True, True)
        put_arp(bar, chord)
        put_pad(bar, chord, 58)
        put_counter(bar, chord)
        if rep == 1: put_stabs(bar, chord)
        put_melody(lead, bar, THEME_B[i], 100, 0)
        bar += 1
# Bridge: rising, 4 bars + a dominant turnaround of 4 bars (E held, drum-less build)
for i in range(4):
    chord = BRIDGE[i]
    put_bass(bar, chord, False, False)
    put_pad(bar, chord, 66)
    put_arp(bar, chord, 56)
    put_melody(counter, bar, BRIDGE_MEL[i], 80)
    bar += 1
for i in range(4):
    chord = "E" if i < 3 else "E"
    put_bass(bar, chord, True, i % 2 == 1)
    put_arp(bar, chord, 60 + 5 * i)
    put_pad(bar, chord, 60)
    put_stabs(bar, chord)
    bar += 1
# Theme A returns with everything
for rep in range(2):
    for i in range(4):
        chord = A_CHORDS[i]
        put_bass(bar, chord, True, True)
        put_arp(bar, chord, 66)
        put_pad(bar, chord, 58)
        put_stabs(bar, chord)
        put_melody(lead, bar, (THEME_A2 if rep == 0 else THEME_B)[i] if rep == 0 else THEME_A[i], 104, 0 if rep == 0 else 12)
        put_counter(bar, chord)
        bar += 1
# Outro: arpeggio and pad fade on Am F C G then a final Am
for i in range(4):
    chord = A_CHORDS[i]
    put_arp(bar, chord, 56 - 8 * i)
    put_pad(bar, chord, 44 - 6 * i)
    if i < 2: put_bass(bar, chord, False, False)
    bar += 1
put_pad(bar, "Am", 40); put_bass(bar, "Am", False, False)
arp.note(bar_start(bar), 81, BAR, 40)
bar += 1

lanes = [bass, arp, pad, lead, counter, stab]
data = b"MThd" + struct.pack(">IHHH", 6, 1, len(lanes), TPQ)
for index, lane in enumerate(lanes):
    data += lane.track(first=index == 0)
out = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "src/ClassicMacIde.Core/Sound/Examples/neon-horizon.mid")
out.write_bytes(data)
print(f"{out}: {bar} bars, {sum(len(l.events) // 2 for l in lanes)} notes, {bar * 16 * 60 / (BPM * 4):.0f} s")
