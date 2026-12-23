#!/usr/bin/env bash
# Builds the Amiga m68k cross compiler (amiga-gcc) into ~/amiga/opt inside WSL. Takes about an hour.
set -euo pipefail

prefix="${HOME}/amiga/opt"
source_dir="${HOME}/amiga/amiga-gcc"

sudo_cmd=""
if [[ $(id -u) -ne 0 ]]; then sudo_cmd="sudo"; fi
${sudo_cmd} apt-get update
${sudo_cmd} apt-get install -y --no-install-recommends build-essential git make wget lhasa libgmp-dev libmpfr-dev \
    libmpc-dev gettext texinfo ncurses-dev rsync autoconf automake bison flex python3 libisl-dev

mkdir -p "${prefix}/bin" "$(dirname "${source_dir}")"
if [[ ! -d "${source_dir}/.git" ]]; then
    git clone --depth 1 https://github.com/AmigaPorts/amiga-gcc.git "${source_dir}"
fi
cd "${source_dir}"
export PATH="${prefix}/bin:${PATH}"
make update
make all -j"$(nproc)" PREFIX="${prefix}"

if [[ ! -x "${prefix}/bin/m68k-amigaos-gcc" ]]; then
    echo "amiga-gcc finished without ${prefix}/bin/m68k-amigaos-gcc" >&2
    exit 1
fi
echo "m68k-amigaos-gcc: ${prefix}/bin/m68k-amigaos-gcc"
