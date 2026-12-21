#!/usr/bin/env bash
# Debugs a Retro68 68k application in MAME's Macintosh Plus through its gdb stub.
#
# Usage: mame-debug.sh <scsi-image> <app-disk.dsk> <app-name> <elf.gdb> <function> [request-file]
#   scsi-image   bootable SCSI image built by mame-prepare.py (it is copied, never modified)
#   app-disk     HFS disk holding the built application
#   elf.gdb      the linked ELF Retro68 writes next to the app (<name>.code.bin.gdb)
#   function     a function in the ELF to stop in (for example a button handler)
#   request-file optional Build & Test request that drives the app (clicks controls)
#
# Prints the call stack at the stop. The ELF is linked at address 0, so the load
# address is found by searching RAM for the function's first bytes (phase 1), then
# the session is replayed with symbols loaded at that base (phase 2). The guest
# boots the same way each run, so the base is stable between the two phases.
set -euo pipefail
image="$1"; app_disk="$2"; app_name="$3"; elf="$4"; function="$5"; request="${6:-}"
toolchain="${HOME}/retro68-build/toolchain"
bridge="$(dirname "$0")/mac-test-bridge.sh"
work="$(mktemp -d)"
port=23946

nm_line="$("${toolchain}/bin/m68k-apple-macos-nm" "${elf}" | grep -E " T ${function}\$" | head -1)"
[[ -n "${nm_line}" ]] || { echo "Function ${function} not found in ${elf}" >&2; exit 1; }
offset=$((16#${nm_line%% *}))
"${toolchain}/bin/m68k-apple-macos-objcopy" -O binary -j .text "${elf}" "${work}/text.bin"
signature="$(xxd -p -s "${offset}" -l 12 "${work}/text.bin" | sed 's/../0x& /g; s/ $//; s/ /, /g')"

boot() {
    cp "${image}" "${work}/boot.hdv"
    if [[ -n "${request}" ]]; then
        bash "${bridge}" install-startup-app "${work}/boot.hdv" "${app_disk}" "${app_name}" \
            ':System Folder:Startup Items' "${request}" > /dev/null
    else
        bash "${bridge}" install-startup-app "${work}/boot.hdv" "${app_disk}" "${app_name}" \
            ':System Folder:Startup Items' > /dev/null
    fi
    (cd "${work}" && timeout 150 mame macplus -rompath "${HOME}/mame/roms" -hard "${work}/boot.hdv" \
        -video none -sound none -seconds_to_run 120 -nothrottle \
        -debug -debugger gdbstub -debugger_port "${port}" > "${work}/mame.log" 2>&1) &
    mame_pid=$!
    sleep 4
}

run_gdb() {  # $1 = gdb command file, $2 = seconds before the guest is interrupted
    timeout -s INT "$2" gdb-multiarch -q -batch -x "$1" 2>&1 || true
    kill "${mame_pid}" 2>/dev/null || true
    wait "${mame_pid}" 2>/dev/null || true
}

# Phase 1: let the app load, interrupt, and search RAM for the function's bytes.
boot
cat > "${work}/phase1.gdb" <<EOF
set endian big
set architecture m68k
set pagination off
target remote localhost:${port}
continue
find /b 0x0, 0x400000, ${signature}
EOF
found="$(run_gdb "${work}/phase1.gdb" 45 | grep -E '^0x[0-9a-f]+$' | head -1)"
[[ -n "${found}" ]] || { echo "Could not locate ${function} in guest memory." >&2; exit 1; }
base=$((found - offset))
printf 'Code base 0x%x (%s found at %s)\n' "${base}" "${function}" "${found}"

# Phase 2: replay with symbols at that base and a breakpoint on the function.
boot
cat > "${work}/phase2.gdb" <<EOF
set endian big
set architecture m68k
set pagination off
target remote localhost:${port}
add-symbol-file ${elf} $(printf '0x%x' "${base}")
break ${function}
continue
bt
info registers pc sp a5
list
EOF
run_gdb "${work}/phase2.gdb" 60
