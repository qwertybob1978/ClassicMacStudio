# Commodore 64 Ultimate: hardware checklist

The IDE support for the Commodore 64 Ultimate (`c64u`) was written from the vendor documentation and tested in VICE and in
unit tests against a fake REST server. **No Ultimate device was available during development, so nothing below has been run
on real hardware.** Run this checklist on a device, record the result next to each line and keep the table up to date. Items marked
**verify** were not stated in the documentation pages that were read. Back to the [platform specification](platform-specs/c64-ultimate.md)
and the [Commodore 64 Ultimate guide](platforms/commodore-64.md#commodore-64-ultimate).

Before you start: firmware 3.12 or newer (the REST password header), the network password set or empty on purpose, the turbo mode in
the Ultimate menu set to "U64 Turbo Registers" (or "TurboEnable Bit"), the REU enabled at 16 MB, and the IDE's *Run > Commodore 64 Ultimate
Settings* filled in (address, board, password) with a successful *Test connection*.

| Area | Check | Result |
|---|---|---|
| Detect | `u64_present()` returns 1 in "U64 Turbo Registers" mode and 0 with the turbo mode "Off"; a `$D030` read of `$FF` does not confuse it. | |
| Speed | For each index 0 to 15 on the U64 and on the Elite-II, `u64_measure_mhz()` is within 10 percent of the table value (the measuring loop was checked in VICE only: it reads 1 MHz there, a little low because VICE steals badline cycles). | |
| Speed | The VIC frame still lasts 20 ms (PAL) at every index: the raster counter keeps its rate under turbo (**verify**). | |
| Speed | CIA timers and raster interrupts behave under turbo (the documentation does not say; the platform never relies on them for game time). | |
| Speed | `u64_turbo_restore()` returns the machine to 1 MHz before BASIC is reached. | |
| REU | Capacity probe `reu_banks()` gives 16, 64 and 256 banks for a 1 MB, 4 MB and 16 MB setting (the probe was checked in VICE with 16 MB: 256). | |
| REU | Stash and fetch of 64 KB blocks round trip; DMA time at 1 MHz and at turbo; `reu_verify` and `reu_swap`. | |
| REU | The REU together with an EasyFlash cartridge of sub type 1 (`$DF00-$DF1F` stays free). | |
| Cartridge | The EasyFlash image of `CrtWriter` (the sample, then one of 64 banks) runs from *Run Cartridge* and from REST `run_crt`; the border colour of the sample cycles. | |
| Cartridge | Bank switching works (`bank_select`); the EasyFlash mode register values for 16 KB mode and the LED bit (**verify**: the header `u64_bank.h` names the register only). | |
| Cartridge | The largest image the device accepts (record it; the documentation gives no limit). Magic Desk (type 19) with 64 banks. | |
| REST | `POST /v1/runners:run_prg` with the PRG as the raw body starts the program: record the accepted upload form and the size limit (**verify**; the IDE falls back to `PUT ...?file=` with the file on a USB stick or in `/flash`). | |
| REST | `POST /v1/runners:run_crt` likewise; `PUT /v1/machine:reset`. | |
| REST | The `X-Password` header with a wrong, right and empty password: 403 for a wrong one and the IDE message "network password is missing or wrong". Behaviour of FTP and telnet with the password. | |
| REST | The firmware versions that were tried (3.11 without the password header, 3.12 and newer). | |
| REST | *Send the speed to the device before running*: the category and item names `U64 Specific Settings` / `CPU Speed` and the value form (MHz) are a guess (**verify**; the program can also set its own speed). | |
| Sound | SID output of the music player at turbo; clicks from RAM writes in `$D400-$D7FF` through the cartridge-slot SID. | |
| 8 SIDs, addresses | Set 8 UltiSIDs; the song with `SidCount` 8 plays 24 voices; each SID answers at `$D400, $D420, $D480, $D4A0, $D500, $D520, $D580, $D5A0`. | |
| 4 SIDs, addresses | Split on A6; `$D400-$D460` each answer. | |
| UltiSID mixer | Level and pan of UltiSID 3 to 8 (the documentation lists 1 and 2 only). | |
| Balance | 8 SID song and effects: no clipping at full polyphony; effect voices audible over the score. | |
| Steal clicks | Effects on reserved voices; no click when an effect ends. | |
| `-sidextra` comparison | Same song in VICE with `-sidextra 7` and on the device. | |
| VICE comparison | The same build runs in VICE with `-reu -reusize 16384` and gives the same ending scripts. | |

Record the board model, firmware version and date with the results.
