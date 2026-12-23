# Documentation review

| File | Open issue | Why it remains open |
|---|---|---|
| [Macintosh guide](platforms/macintosh.md#compatibility-evidence) | Exact Color Classic and PowerBook 165c compatibility, additional candidate models, and the PowerPC build path | The recorded colour runs used a generic Basilisk II model. Exact-model runs require additional matching media, and the IDE has no PowerPC build path. |
| [DOS / PC guide](platforms/dos-pc.md) | PCem hardware-specific run and input coverage | The recorded runs cover DOSBox-X. Other combinations depend on the machine, ROMs and guest driver setup. |
| [Amiga guide](platforms/amiga.md#debugging-and-compatibility-gaps) | Spreadsheet on Kickstart 1.3 | The recorded spreadsheet checks used later Kickstart profiles. A 1.3 run requires a compatible IEEE math library setup. |
| [Commodore guide](platforms/commodore-64.md#commodore-128-z80-console) | Native C128 and CP/M application self-tests | The native C128 self-test builds exceeded the bank limit. CP/M guest file tests require a booted console session and manual launch. |
| [Ultimate checklist](hardware-checklist-c64u.md) | First physical run, turbo, REU and cartridge checks | The captured evidence covers VICE and a test server. Real-device results are still needed. |
| [Visual editing plan](wysiwyg-editing.md) | Live game view and remaining game-to-Level conversions | The Level editor works with the shipped Cellar Chase project. Other runtime conversions and live playtesting are planned. |
| [Game captures](games-overview.md) | Incomplete screenshot coverage including Pong Duel | The gallery records selected runs. The withheld screenshots need fresh guest captures. |
