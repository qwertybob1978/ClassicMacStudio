#!/bin/bash
# Builds an Amiga LVGL program in WSL.   build.sh <runtime-dir> <project-dir> <output-file>
# LVGL objects are cached in <project>/build/lvgl-obj so only the first build compiles the whole library.
set -e
CPU="${CPU:-68000}"   # 68000 runs everywhere; CPU=68020 is faster on A1200/A4000
RUNTIME="$1"; PROJECT="$2"; OUT="$3"
PREFIX="${AMIGA_GCC_PREFIX:-$HOME/amiga/opt}"
export PATH="$PREFIX/bin:$PATH"
LVGL="${LVGL_DIR:-$RUNTIME/../../dos/runtime/third_party/lvgl-v8.3}"
OBJ="$PROJECT/build/lvgl-obj-$CPU${OPT:+$OPT}"
if [ "${KICK13:-0}" = 1 ]; then OBJ="$OBJ-kick13"; fi
mkdir -p "$OBJ" "$(dirname "$OUT")"
# The shared cs_gui interface and drivers (platforms/lvgl).
COMMON="$RUNTIME/../../lvgl"
# A Workbench project carries retro_wb.c in src: its form lives in a Workbench window instead of on its own screen.
if [ -f "$PROJECT/src/retro_wb.c" ]; then DRIVER="$RUNTIME/amiga_gui_wb.c"; else DRIVER="$RUNTIME/amiga_gui.c"; fi
RUNTIME_SOURCES=("$DRIVER" "$RUNTIME/amiga_mem.c" "$RUNTIME/c2p.c" "$COMMON/cs_gui_theme.c")
# A program with its own main() (instead of the usual loop) keeps it.
grep -Ehs '\bint[[:space:]]+main[[:space:]]*\(' "$PROJECT"/src/*.c | grep -qv ';' || RUNTIME_SOURCES+=("$COMMON/cs_gui_main.c")
# KICK13=1 links libnix's start-up for Kickstart 1.3.
if [ "${KICK13:-0}" = 1 ]; then CRT="-mcrt=nix13"; else CRT="-noixemul"; fi
CFLAGS="${OPT:--O2} $CRT -m$CPU -fomit-frame-pointer -I$RUNTIME -I$RUNTIME/../../lvgl -I$LVGL -I$LVGL/src -DLV_CONF_INCLUDE_SIMPLE -DLV_LVGL_H_INCLUDE_SIMPLE -w $EXTRA_CFLAGS"
objs=()
compile() { # source object
  if [ ! -f "$2" ] || [ "$1" -nt "$2" ] || [ "$RUNTIME/lv_conf.h" -nt "$2" ]; then
    m68k-amigaos-gcc $CFLAGS -c "$1" -o "$2"
  fi
}
for dir in core draw hal misc font widgets extra; do
  while IFS= read -r f; do
    o="$OBJ/$(echo "${f#$LVGL/src/}" | tr '/' '_').o"
    compile "$f" "$o" &
    objs+=("$o")
    while [ "$(jobs -r | wc -l)" -ge 8 ]; do sleep 0.05; done
  done < <(find "$LVGL/src/$dir" -name '*.c' | sort)
done
wait
for f in "${RUNTIME_SOURCES[@]}" "$PROJECT"/src/*.c; do
  o="$OBJ/app_$(basename "$f").o"
  m68k-amigaos-gcc $CFLAGS -I"$PROJECT/src" -c "$f" -o "$o"
  objs+=("$o")
done
m68k-amigaos-gcc $CRT -o "$OUT" "${objs[@]}" -lm
ls -l "$OUT"
