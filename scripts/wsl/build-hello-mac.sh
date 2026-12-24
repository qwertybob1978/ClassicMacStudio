#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd -- "${script_dir}/../.." && pwd)"
source_dir="${1:-${repo_root}/tutorial/samples/hello-mac}"
build_dir="${2:-${repo_root}/.local-tools/retro68-hello-mac-build}"
app_name="${3:-HelloMac}"
toolchain_dir="${4:-${HOME}/retro68-build/toolchain}"
case "${toolchain_dir}" in
    '~/'*) toolchain_dir="${HOME}/${toolchain_dir:2}" ;;
    '$HOME/'*) toolchain_dir="${HOME}/${toolchain_dir:6}" ;;
esac
toolchain_file="${toolchain_dir}/m68k-apple-macos/cmake/retro68.toolchain.cmake"

if [[ ! "${app_name}" =~ ^[A-Za-z][A-Za-z0-9_]{0,30}$ ]]; then
    echo "Application name must start with a letter and contain only letters, digits, or underscores." >&2
    exit 1
fi

if [[ ! -f "${toolchain_file}" ]]; then
    echo "Retro68 68k toolchain is missing: ${toolchain_file}" >&2
    echo "Run scripts/wsl/build-retro68.sh first." >&2
    exit 1
fi

if [[ ! -f "${source_dir}/CMakeLists.txt" ]]; then
    echo "Application source directory has no CMakeLists.txt: ${source_dir}" >&2
    exit 1
fi

cmake -S "${source_dir}" \
    -B "${build_dir}" \
    -DCMAKE_TOOLCHAIN_FILE="${toolchain_file}" \
    -DCLASSICMAC_RUNTIME_DIR="${repo_root}/platforms/mac/runtime" \
    -DLVGL_DIR="${repo_root}/platforms/dos/runtime/third_party/lvgl-v8.3"
cmake --build "${build_dir}" --target "${app_name}_APPL" --parallel

artifact="${build_dir}/${app_name}.dsk"
if [[ ! -f "${artifact}" ]]; then
    echo "Retro68 build completed without the expected artifact: ${artifact}" >&2
    exit 1
fi

sha256sum "${artifact}"
