# ClassicStudio documentation

## Start here

- [Project README](../README.md) introduces ClassicStudio, its targets and its features.
- [Getting started](getting-started.md) takes a Windows setup from installation to its first project.
- [Installing tools](installing-tools.md) covers the tool installer and configuring tool paths.
- [User manual](userManual.md) explains the wizard, workspace, editors and build commands.
- [RetroBASIC reference](retrobasic-reference.md) describes the BASIC that is compiled for the retro machines.
- [Courses](courses/README.md) are five chapter-by-chapter courses: C, RetroBASIC, FreeRTOS, game design, requirements and testing.
- [C coding standard](coding-standard.md) gives the rules for C code in the courses and new code.
- [Sound tutorial](sound-tutorial.md) arranges a public-domain song over eight SIDs and plays it in a game.
- [Tutorials](../tutorial/README.md) maps the Macintosh walkthroughs to their editable sample projects.
- [Notepad tutorial](../tutorial/guides/classic-mac-for-dummies-1-notepad.md) builds a note editor with save and load.
- [Serial Terminal tutorial](../tutorial/guides/classic-mac-for-dummies-2-serial-terminal.md) connects a guest terminal to the Windows IDE.
- [Treasure Cave tutorial](../tutorial/guides/classic-mac-for-dummies-3-text-based-game.md) builds a small text adventure.
- [RetroTerm tutorial](../tutorial/guides/classic-mac-for-dummies-4-retroterm.md) builds a standalone Macintosh serial terminal.
- [Notepad sample](../tutorial/samples/notepad/README.md) describes the starter files and expected behaviour.
- [Serial Terminal sample](../tutorial/samples/serial-terminal/README.md) records the demo setup and its validation status.
- [Treasure Cave sample](../tutorial/samples/text-adventure/README.md) describes the project and its puzzle.
- [Edit an HCM case](../tutorial/games/adventure/investigation/hcm/README.md) walks through the editable investigation assets.

## Per platform

- [Macintosh](platforms/macintosh.md) covers Retro68, 68k System 7, PowerPC status, native and LVGL forms, and guest testing.
- [MS-DOS / PC](platforms/dos-pc.md) covers Open Watcom, DOSBox-X, PCem, FreeRTOS/LVGL and mouse support.
- [Amiga](platforms/amiga.md) covers amiga-gcc, WinUAE, Kickstart and compact and high-resolution applications.
- [Panels on the Amiga](amiga-panels.md) is the design for porting the MS-DOS window system to the A500 and A1200, and says what is built.
- [Commodore 64 / 128](platforms/commodore-64.md) covers cc65, VICE and PETSCII and graphical forms.
- [Commodore 64 Ultimate](platforms/commodore-64.md#commodore-64-ultimate) covers REU, turbo, cartridge and hardware deployment.
- [CP/M on the C128](platforms/commodore-64.md#commodore-128-z80-console) covers Z88DK, the Z80 and console templates.
- [Apple II](platforms/apple-ii.md) covers cc65, ProDOS disk creation, AppleWin and the enhanced 128 KB IIe.
- [Ultimate hardware checklist](hardware-checklist-c64u.md) records what to verify during the first physical run.

## Editors

- [Editor specifications](editor-specs.md) defines the common editor contract and Mesh, Generator and Config formats.
- [Level editor](editor-specs/level-editor.md) specifies layered maps, validation and C export.
- [Tech editor](editor-specs/tech-editor.md) specifies dependency graphs and generated prerequisite tables.
- [Terrain editor](editor-specs/terrain-editor.md) specifies height maps, brushes, lighting and preview.
- [Unit editor](editor-specs/unit-editor.md) specifies layered art, facings and gameplay properties.
- [Visual editing plan](wysiwyg-editing.md) tracks map conversions and the proposed live game preview.

## Games

- [Platforms, examples and tests](platforms-and-examples.md) shows starter workspaces, examples and ending tests.
- [Example game captures](games-overview.md) compares recorded guest screenshots across profiles.
- [Game archetype progress](game-progress.md) tracks available examples and remaining genres.
- [Performance improvement manual](improvement-manual.md) tracks rendering optimizations and target trade-offs.
- [Macintosh capture notes](overview-parts/mac.md) records the Mini vMac Plus observations.
- [DOS capture notes](overview-parts/dos-vga.md) records the DOSBox-X VGA observations.
- [Amiga capture notes](overview-parts/amiga.md) records the WinUAE A1200 observations.
- [C64 capture notes](overview-parts/c64.md) records the VICE x64sc observations and visual gaps.
- [Apple II capture notes](overview-parts/apple2.md) records the AppleWin observations and memory limits.
- [Vector Arena](games/types/action/arena/vector-arena.md) covers wireframe combat and editable meshes.
- [Kiln Circuit](games/types/action/fighting/kiln-circuit.md) covers the fighting example and move data.
- [Orbit Pinball](games/types/action/pinball/scrolling-pinball.md) covers the scrolling pinball table and physics.
- [Comet Courier](games/types/action/platform/side-scrolling-platformer.md) covers the scrolling platform game.
- [Ember Ledges](games/types/action/platform/single-screen-platformer.md) covers the single-screen platform game.
- [Glass Archive](games/types/action/stealth/glass-archive.md) covers the stealth example and guarded maps.
- [Torchlight Crypt](games/types/adventure/action-adventure/top-down-action-adventure.md) covers the top-down action adventure.
- [HCM](games/types/adventure/investigation/hcm.md) covers the museum mystery, its cases and controls.
- [HCM sources and credits](games/types/adventure/investigation/SOURCES.md) documents the museum assets and attribution.
- [Flip Fields](games/types/board/reversi/flip-fields.md) covers the Reversi-style game and opponent levels.
- [Twenty-One Table](games/types/cards/blackjack/twentyone-table.md) covers the blackjack-style game and bankroll rules.
- [Lucky Reels](games/types/casino/slot-machine/lucky-reels.md) covers the slot machine and payout tables.
- [Switchboard](games/types/educational/educational/logic-games.md) covers the light-toggling logic example.
- [Cellar Chase](games/types/maze/maze/maze-chase.md) covers maze rules, ghosts and scoring.
- [Depot Shift](games/types/puzzle/logic-and-spatial/sokoban-puzzle.md) covers the crate-pushing puzzle and levels.
- [Sunset Circuit](games/types/racing/pseudo-3d/pseudo-3d-racing.md) covers racing and the Track editor.
- [Crypt Delve](games/types/role-playing/dungeon/crypt-delve.md) covers seeded dungeons and the Generator editor.
- [Bellroot Caravan](games/types/role-playing/party/bellroot-caravan.md) covers party exploration and battles.
- [Starfall Guard](games/types/shooter/shoot-em-up/fixed-shooter.md) covers the fixed shooter and wave setup.
- [Canyon Strike](games/types/shooter/shoot-em-up/horizontal-scrolling-shooter.md) covers the scrolling shooter and its target limits.
- [Metro Planner](games/types/simulation/city-builder/metro-planner.md) covers city building and editable rule tables.
- [Pong Duel](games/types/sports/local-multiplayer/pong-duel.md) covers local multiplayer and control bindings.
- [Touchline Cup](games/types/sports/team/association-football.md) covers turn-based football.
- [Watershed Councils](games/types/strategy/other/4x-strategy-precursor.md) covers the strategy map and victory conditions.
- [Breakwater Ledger](games/types/strategy/other/logistics-strategy.md) covers trading and logistics.
- [Floodplain Signals](games/types/strategy/tactics/floodplain-signals.md) covers grid tactics and mission objectives.

## Specifications

- [Commodore 64 Ultimate specification](platform-specs/c64-ultimate.md) defines the platform phases and planned advanced editions.
- [Mars Conquest](game-specs/mars-conquest.md) specifies a real-time strategy game.
- [Ridgefall](game-specs/bump-mapped-fps.md) specifies a bump-mapped first-person game.
- [RetroTerm specification](retroterm-specification.md) defines behaviour and requirements for the Macintosh terminal.
- [Serial Agent protocol](serial-agent-protocol.md) specifies the byte-level host and guest exchange.

## Reference

- [Developer manual](developerManual.md) describes architecture, project formats and extension points.
- [Development and validation](development.md) describes the host build and test commands and target evidence.
- [Toolchains and emulators](toolchain-and-emulators.md) maps build and run workflows to target guides.
- [ROMs and media](roms-and-media.md) identifies separately supplied system software and emulator media.
- [Compatibility matrix](compatibility-matrix.md) summarizes recorded evidence and unverified profiles.
- [Documentation review](documentation-review.md) records unresolved verification gaps.
- [Open work](open-work.md) lists what is still to do, with progress.
- [Classic C and Retro68](classic-c-language.md) explains C conventions and the Macintosh Toolbox.
- [Macintosh debug architecture](debug-architecture.md) records the MAME and GDB spike.
- [Spreadsheet formulas](spreadsheet-formulas.md) describes functions, number formats and the save format.
- [Serial and transfer components](serial-and-transfer.md) describes the Macintosh serial tools and demo.
- [Serial Agent manual](serial-agent-manual.md) explains host connection and guest menus.
- [Serial Agent deployment](serial-agent-deployment.md) covers building, installing and testing the agent.
- [RetroTerm feasibility sample](../feasibility/samples/retroterm/README.md) describes the terminal source and build.
- [Serial Agent feasibility sample](../feasibility/samples/serial-agent/README.md) describes the agent sample and artifacts.
- [Toolchain scripts](../platforms/README-toolchains.md) lists the platform compiler entry points.
- [DOS runtime](../platforms/dos/README.md) describes the FreeRTOS and LVGL build and display drivers.
- [Hercules LVGL example](../platforms/dos/runtime/examples/hercules-lvgl-demo/README.md) documents the DOS runtime demo.
- [LVGL provenance](../platforms/dos/runtime/third_party/lvgl-v8.3/UPSTREAM.md) records the vendored version and source.
- [LVGL SDL notes](../platforms/dos/runtime/third_party/lvgl-v8.3/src/draw/sdl/README.md) describe the upstream SDL drawing backend.
- [LVGL extras](../platforms/dos/runtime/third_party/lvgl-v8.3/src/extra/README.md) describes the upstream optional modules.
- [LVGL fragments](../platforms/dos/runtime/third_party/lvgl-v8.3/src/extra/others/fragment/README.md) documents the upstream fragment module.
- [Third-party notices](../THIRD-PARTY-NOTICES.md) records third-party licences and attribution.
- [Music example licences](../MUSIC-EXAMPLES-LICENSES.md) records the credits for bundled scores.
- [Tutorial game licence](../tutorial/games/LICENSE-NOTICE.md), [Hello Mac licence](../tutorial/samples/hello-mac/LICENSE-NOTICE.md),
  [Notepad licence](../tutorial/samples/notepad/LICENSE-NOTICE.md), [Serial Terminal licence](../tutorial/samples/serial-terminal/LICENSE-NOTICE.md)
  and [Treasure Cave licence](../tutorial/samples/text-adventure/LICENSE-NOTICE.md) identify the terms for the tutorial assets and sample code.
