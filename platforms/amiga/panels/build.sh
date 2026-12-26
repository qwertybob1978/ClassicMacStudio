#!/bin/bash
# Builds Panels for the Amiga (Kickstart 1.3 and later) in WSL.   build.sh <output-folder>
# CPU=68000 (default, runs everywhere) or CPU=68020. Objects are cached in the output folder.
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="$1"; CPU="${CPU:-68000}"
PREFIX="${AMIGA_GCC_PREFIX:-$HOME/amiga/opt}"; export PATH="$PREFIX/bin:$PATH"
DESKTOP="$HERE/../../dos/desktop"
LVGL="$HERE/../../dos/runtime/third_party/lvgl-v8.3"
OBJ="$OUT/obj-$CPU"; mkdir -p "$OBJ"
CRT13="-mcrt=nix13"
BASE="-Os -msoft-float -m$CPU -fomit-frame-pointer -DLV_CONF_INCLUDE_SIMPLE -DLV_LVGL_H_INCLUDE_SIMPLE -DLV_BIG_ENDIAN_SYSTEM=1 -I$HERE -I$DESKTOP -I$LVGL -I$LVGL/src"
objs=()
compile() { # source object flags
  if [ ! -f "$2" ] || [ "$1" -nt "$2" ] || [ "$DESKTOP/lv_conf.h" -nt "$2" ] || [ "$HERE/lv_conf.h" -nt "$2" ]; then m68k-amigaos-gcc $BASE $3 -w -c "$1" -o "$2"; fi
}
for dir in core draw hal misc font widgets extra; do
  while IFS= read -r f; do
    case "$f" in *lv_font_montserrat*|*lv_font_dejavu*|*lv_font_simsun*|*lv_font_unscii_16*) continue;; esac
    o="$OBJ/$(echo "${f#$LVGL/src/}" | tr '/' '_').o"
    compile "$f" "$o" "$CRT13" &
    objs+=("$o")
    while [ "$(jobs -r | wc -l)" -ge 8 ]; do sleep 0.05; done
  done < <(find "$LVGL/src/$dir" -name '*.c' | sort)
done
wait
# The shared desktop, seen through the DOS words of compat/.
SHARED="-I$HERE -I$HERE/compat -I$HERE/../../dos/runtime -I$HERE/../runtime -include $HERE/compat/panels_compat.h"
for f in "$DESKTOP"/dwm_{shell,color,cursor,icon,icon_data,lvgl,support}.c "$DESKTOP"/apps/app_{taskman,control,clock,calc}.c "$HERE"/apps_table.c "$HERE"/panels_rtos.c; do
  o="$OBJ/$(basename "$f").o"; compile "$f" "$o" "$SHARED $CRT13"; objs+=("$o")
done
# The machine side reads the 3.x headers (for the AGA screen calls); the program still starts on Kickstart 1.3.
MACHINE="-I$HERE -I$DESKTOP -I$HERE/../../dos/runtime -I$HERE/../runtime -idirafter $HERE/compat -include $HERE/compat/panels_compat.h"
for f in "$HERE/panels_amiga.c" "$HERE/../runtime/c2p.c"; do
  o="$OBJ/$(basename "$f").o"; compile "$f" "$o" "$MACHINE -noixemul"; objs+=("$o")
done
# Software floating point: a bare boot disk has none of Workbench's math libraries.
m68k-amigaos-gcc -mcrt=nix13 -msoft-float -m$CPU -o "$OUT/Panels" "${objs[@]}"
ls -l "$OUT/Panels"
