import {
  buildGameCoverageReport,
  buildGraphicsReport,
  findGameCoverageGaps,
  readArchetypes,
  readGameTypes,
} from "../../scripts/lib/game-coverage.ts";

function equal(actual: unknown, expected: unknown) {
  if (JSON.stringify(actual) !== JSON.stringify(expected)) {
    throw new Error(
      `Expected ${JSON.stringify(expected)}, got ${JSON.stringify(actual)}`,
    );
  }
}

const root = new URL("../../", import.meta.url);
const mapping = await Deno.readTextFile(
  new URL("docs/game-type-mapping.csv", root),
);
const archetypes = readArchetypes(
  await Deno.readTextFile(new URL("docs/game-type-coverage.md", root)),
);
const [header] = mapping.trimStart().split(/\r?\n/);

Deno.test("game mapping covers every approved game type and feasible platform", () => {
  const games = readGameTypes(mapping, archetypes);
  equal(games.length, 371);
  equal(new Set(games.map((game) => game.archetype)).size, 35);
  equal(games.reduce((sum, game) => sum + game.platforms.length, 0), 2066);
});

Deno.test("game mapping handles quoted fields and includes reduced and text platforms", () => {
  const [game] = readGameTypes(
    header + '\r\nAction,Arcade,"Run, ""jump""",,FIXED_ARCADE,SPR,FRTNNN\r\n',
    archetypes,
  );
  equal(game, {
    id: "action/arcade/run-jump",
    name: 'Run, "jump"',
    archetype: "FIXED_ARCADE",
    platforms: ["mac", "dos", "amiga"],
  });
});

Deno.test("coverage requires a type manual and nonempty pack files", async () => {
  const [game] = readGameTypes(
    header + "\nAction,Arcade,Run,,FIXED_ARCADE,SPR,FTNNNN",
    archetypes,
  );
  const directory = await Deno.makeTempDir();
  const base = `${directory}/`;
  const fixture = new URL("file:///");
  fixture.pathname = base.replaceAll("\\", "/");
  const docs = `docs/games/types/${game.id}.md`;
  const macPack = `tutorial/games/${game.id}/mac/pack.json`;
  const dosPack = `tutorial/games/${game.id}/dos/pack.json`;
  async function write(path: string, value: string) {
    const file = new URL(path, fixture);
    await Deno.mkdir(new URL(".", file), { recursive: true });
    await Deno.writeTextFile(file, value);
  }
  async function gaps() {
    return await Array.fromAsync(findGameCoverageGaps(fixture, [game]));
  }
  try {
    equal((await gaps()).map((gap) => gap.path), [docs, macPack, dosPack]);
    await write(docs, "# Run\n<!-- Add the manual here -->");
    equal((await gaps())[0].reason, "Expected the game title and manual text");
    await write(docs, "# A different game\nUse the arrow keys to move.");
    equal((await gaps())[0].reason, "Expected the game title and manual text");
    await write(docs, "# Run\nUse the arrow keys to move.");
    const pack = {
      version: 1,
      gameType: game.id,
      archetype: game.archetype,
      platform: "mac",
      files: ["level.bin"],
    };
    await write(macPack, JSON.stringify(pack));
    equal((await gaps())[0].reason, "Missing data file: level.bin");
    await write(`tutorial/games/${game.id}/mac/level.bin`, "example data");
    await write(
      dosPack,
      JSON.stringify({ ...pack, platform: "dos", files: ["../mac/level.bin"] }),
    );
    equal(await gaps(), [
      {
        kind: "pack",
        gameId: game.id,
        platform: "dos",
        path: dosPack,
        reason: "Pack must list its data files with relative paths",
      },
    ]);
    const incomplete = await buildGameCoverageReport(fixture, [game]);
    equal(incomplete.manuals, { complete: 1, expected: 1 });
    equal(incomplete.packs, { complete: 1, expected: 2 });
    equal(incomplete.platforms.slice(0, 3), [
      { platform: "mac", complete: 1, expected: 1 },
      { platform: "dos", complete: 0, expected: 1 },
      { platform: "amiga", complete: 0, expected: 0 },
    ]);
    await write(dosPack, JSON.stringify({ ...pack, platform: "dos" }));
    await write(`tutorial/games/${game.id}/dos/level.bin`, "DOS example data");
    const complete = await buildGameCoverageReport(fixture, [game]);
    equal(complete.packs, { complete: 2, expected: 2 });
    equal(complete.gaps, []);
  } finally {
    await Deno.remove(directory, { recursive: true });
  }
});

Deno.test("repository report recognizes the playable game examples", async () => {
  const games = readGameTypes(mapping, archetypes);
  const report = await buildGameCoverageReport(root, games);
  const examples = [
    ["educational/educational/logic-games", "cpm"],
    ["strategy/other/logistics-strategy", "cpm"],
    ["strategy/other/4x-strategy-precursor", "cpm"],
    ["sports/team/association-football", "dos"],
    ["puzzle/logic-and-spatial/sokoban-puzzle", "cpm"],
  ] as const;
  for (const [id, platform] of examples) {
    if (
      !games.some((game) => game.id === id && game.platforms.includes(platform))
    ) {
      throw new Error(
        `Missing ${platform} example in the coverage mapping: ${id}`,
      );
    }
    equal(
      report.gaps.some((gap) =>
        gap.gameId === id &&
        (gap.kind === "manual" || gap.platform === platform)
      ),
      false,
    );
  }
});

Deno.test("graphics report counts text and graphical variants per platform", () => {
  const games = readGameTypes(
    header +
      "\nAction,Arcade,Run,,MAZE,SPR,FFFFFT\nSimulation,Business,Shop,,MGMT_SIM,TBL,FFFRRT\nAction,Arcade,Jump,,PLATFORM,SPR,FFFFRN",
    archetypes,
  );
  const files = new Set([
    "maze_gfx.h",
    "harbor_gfx.h",
    "retro_gfx_c64.c",
    "retro_gfx_hercules.c",
  ]);
  const report = buildGraphicsReport(games, files);
  equal(report.engines, ["harbor-management", "cellar-chase"]);
  equal(report.archetypes, ["MAZE", "MGMT_SIM"]);
  equal(
    report.platforms.map((
      item,
    ) => [item.platform, item.text, item.graphics, item.status]),
    [
      ["mac", 3, 2, "backend pending"],
      ["dos", 3, 2, "ready"],
      ["amiga", 3, 2, "backend pending"],
      ["c64", 3, 2, "ready"],
      ["apple2", 3, 2, "backend pending"],
      ["cpm", 2, 0, "text only"],
    ],
  );
});

Deno.test("repository has graphical engines and the text layer stays complete", async () => {
  const games = readGameTypes(mapping, archetypes);
  const report = await buildGameCoverageReport(root, games);
  equal(report.graphics.engines.length, 9);
  equal(report.graphics.platforms.at(-1)?.status, "text only");
  equal(report.graphics.platforms.every((item) => item.text > 0), true);
});
