#!/usr/bin/env bash
# Builds the Acorn cross compiler (GCCSDK 3.4.6, APCS-26 and APCS-32, with drlink) into ~/riscos-apcs26 inside WSL.
# The sources come from one pinned commit, and its build.sh checks their SHA256SUMS before it builds.
set -euo pipefail

prefix="${HOME}/riscos-apcs26"
source_dir="${HOME}/riscos/gcc-apcs26"
commit="17d30b1502d341817596df4c30747947b4dc0ac9"

sudo_cmd=""
if [[ $(id -u) -ne 0 ]]; then sudo_cmd="sudo"; fi
${sudo_cmd} apt-get update
${sudo_cmd} apt-get install -y --no-install-recommends build-essential clang bison flex m4 xz-utils make patch git ca-certificates

mkdir -p "$(dirname "${source_dir}")"
if [[ ! -d "${source_dir}/.git" ]]; then
    git clone https://github.com/acorn-playground/gcc-apcs26.git "${source_dir}"
fi
cd "${source_dir}"
git fetch origin
git checkout --detach "${commit}"
PREFIX="${prefix}" JOBS="$(nproc)" ./build.sh

if [[ ! -x "${prefix}/bin/gcc" || ! -x "${prefix}/bin/drlink" ]]; then
    echo "The build finished without ${prefix}/bin/gcc and drlink" >&2
    exit 1
fi
echo "RISC OS compiler: ${prefix}/bin/gcc"
