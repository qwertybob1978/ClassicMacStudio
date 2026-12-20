#!/usr/bin/env python3
"""Prepares what a MAME debug session needs (all outputs are git-ignored).

  mame-prepare.py roms  <plus-v3-rom> <mame-roms-dir>
      Splits the Macintosh Plus v3 ROM into MAME's two even/odd chips and adds a
      placeholder keyboard ROM (MAME warns about its checksum but runs).
  mame-prepare.py image <driver-header-source> <hfs-volume> <output.hdv>
      Builds a bootable SCSI disk: the first 96 blocks (driver descriptor,
      partition map and an Apple_Driver43 driver) are taken from an existing
      Apple-partitioned image, followed by the raw HFS System volume.
"""
import os
import struct
import sys


def roms(rom_path, roms_dir):
    data = open(rom_path, 'rb').read()
    if len(data) != 131072:
        raise SystemExit('Expected the 128 KB Macintosh Plus v3 ROM.')
    target = os.path.join(roms_dir, 'macplus')
    os.makedirs(target, exist_ok=True)
    open(os.path.join(target, '342-0341-c.u6d'), 'wb').write(data[0::2])
    open(os.path.join(target, '342-0342-b.u8d'), 'wb').write(data[1::2])
    keyboard = os.path.join(target, '341-0332-a.bin')
    if not os.path.exists(keyboard):
        open(keyboard, 'wb').write(bytes(1024))
    print('MAME macplus ROM set written to', target)


def image(header_source, volume_path, output):
    header = open(header_source, 'rb').read(96 * 512)
    volume = open(volume_path, 'rb').read()
    if len(volume) % 512 or header[:2] != b'ER' or len(header) != 96 * 512:
        raise SystemExit('Unexpected header or volume size.')
    blocks = len(volume) // 512
    out = bytearray(header)
    out[4:8] = struct.pack('>I', 96 + blocks)
    entry = bytearray(out[512 * 3:512 * 4])
    if entry[:2] != b'PM' or entry[48:58] != b'Apple_HFS\0':
        raise SystemExit('Partition map entry 3 is not the HFS partition.')
    entry[8:12] = struct.pack('>I', 96)
    entry[12:16] = struct.pack('>I', blocks)
    entry[84:88] = struct.pack('>I', blocks)
    out[512 * 3:512 * 4] = entry
    os.makedirs(os.path.dirname(os.path.abspath(output)), exist_ok=True)
    open(output, 'wb').write(bytes(out) + volume)
    print('Bootable SCSI image written:', output)


if __name__ == '__main__':
    if len(sys.argv) == 4 and sys.argv[1] == 'roms':
        roms(sys.argv[2], sys.argv[3])
    elif len(sys.argv) == 5 and sys.argv[1] == 'image':
        image(sys.argv[2], sys.argv[3], sys.argv[4])
    else:
        raise SystemExit(__doc__)
