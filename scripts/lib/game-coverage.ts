export const gamePlatforms = [
  "mac",
  "dos",
  "amiga",
  "c64",
  "apple2",
  "cpm",
] as const;
export type GamePlatform = typeof gamePlatforms[number];

export interface GameType {
  id: string;
  name: string;
  archetype: string;
  platforms: GamePlatform[];
}

const columns =
  "Main genre,Subcategory,Game type,Representative example,Archetype,Editors,Feasibility mac/dos/amiga/c64/apple2/cpm";
const csvRow = /^(?:"(?:[^"]|"")*"|[^",]*)(?:,(?:"(?:[^"]|"")*"|[^",]*))*$/;
const csvField = /(?:^|,)(?:"((?:[^"]|"")*)"|([^",]*))/g;

function readRow(row: string): string[] {
  if (!csvRow.test(row)) throw new Error("Invalid CSV fields");
  return Array.from(
    row.matchAll(csvField),
    (match) => match[1]?.replaceAll('""', '"') ?? match[2],
  );
}

function slug(value: string): string {
  return value.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");
}

export function readGameTypes(
  csv: string,
  archetypes: ReadonlySet<string>,
): GameType[] {
  const [header, ...rows] = csv.replace(/^\uFEFF/, "").trimEnd().split(/\r?\n/);
  if (header !== columns) throw new Error("Unexpected game mapping CSV header");
  const ids = new Set<string>();
  const games = rows.map((row, index) => {
    try {
      const fields = readRow(row);
      const [genre, category, name, , archetype, editors, feasibility] = fields;
      if (
        fields.length !== 7 || !archetypes.has(archetype) || !editors.trim() ||
        !/^[FRTN]{6}$/.test(feasibility)
      ) {
        throw new Error(
          "Expected seven fields, a known archetype, editors and six feasibility codes",
        );
      }
      const parts = [genre, category, name].map(slug);
      const id = parts.join("/");
      if (parts.some((part) => !part) || ids.has(id)) {
        throw new Error(`Empty or duplicate game type path: ${id}`);
      }
      ids.add(id);
      return {
        id,
        name,
        archetype,
        platforms: gamePlatforms.filter((_, position) =>
          feasibility[position] !== "N"
        ),
      };
    } catch (error) {
      throw new Error(
        `Game mapping row ${index + 2}: ${
          error instanceof Error ? error.message : error
        }`,
      );
    }
  });
  if (games.length === 0) throw new Error("Game mapping is empty");
  return games;
}

export function readArchetypes(coverageDoc: string): Set<string> {
  return new Set(
    Array.from(
      coverageDoc.matchAll(/^\| `([A-Z][A-Z0-9_]+)` /gm),
      (match) => match[1],
    ),
  );
}

/** Archetypes that have a graphical engine on retro_gfx.h; an engine counts once its <game>_gfx.h exists. */
export const graphicsEngines = [
  { header: "depot_gfx.h", game: "depot-shift", archetype: "PUZZLE_GRID" },
  { header: "football_gfx.h", game: "touchline-football", archetype: "SPORTS" },
  {
    header: "watershed_gfx.h",
    game: "watershed-strategy",
    archetype: "STRATEGY_MAP",
  },
  { header: "harbor_gfx.h", game: "harbor-management", archetype: "MGMT_SIM" },
  { header: "maze_gfx.h", game: "cellar-chase", archetype: "MAZE" },
  { header: "arcade_gfx.h", game: "starfall-guard", archetype: "FIXED_ARCADE" },
  { header: "ledge_gfx.h", game: "ember-ledges", archetype: "PLATFORM" },
  { header: "canyon_gfx.h", game: "canyon-strike", archetype: "SCROLLER" },
  {
    header: "crypt_gfx.h",
    game: "torchlight-crypt",
    archetype: "ACTION_TOPDOWN",
  },
] as const;

/** The retro_gfx_<platform>.c backends per platform; DOS has one per display (any one makes DOS ready). */
export const graphicsBackends: Record<GamePlatform, readonly string[]> = {
  mac: ["retro_gfx_mac.c"],
  dos: [
    "retro_gfx_vga13h.c",
    "retro_gfx_cga320.c",
    "retro_gfx_cga640.c",
    "retro_gfx_hercules.c",
  ],
  amiga: ["retro_gfx_amiga.c"],
  c64: ["retro_gfx_c64.c"],
  apple2: ["retro_gfx_apple2.c"],
  cpm: [],
};

export const gamesDirectory = "src/ClassicMacIde.Core/Platforms/Source/Games";

export type GraphicsStatus = "ready" | "backend pending" | "text only";

/**
 * Text versus graphics per platform. Every feasible type has the text layer (retro_game.h); a type also has a
 * graphical variant when its archetype has a graphical engine. `files` are the file names in the Games folder.
 */
export function buildGraphicsReport(
  games: GameType[],
  files: ReadonlySet<string>,
) {
  const engines = graphicsEngines.filter((engine) => files.has(engine.header));
  const archetypes = new Set<string>(engines.map((engine) => engine.archetype));
  const platforms = gamePlatforms.map((platform) => {
    const feasible = games.filter((game) => game.platforms.includes(platform));
    const backends = graphicsBackends[platform].filter((name) =>
      files.has(name)
    );
    const status: GraphicsStatus = graphicsBackends[platform].length === 0
      ? "text only"
      : backends.length
      ? "ready"
      : "backend pending";
    return {
      platform,
      text: feasible.length,
      graphics: graphicsBackends[platform].length === 0
        ? 0
        : feasible.filter((game) => archetypes.has(game.archetype)).length,
      status,
      backends,
    };
  });
  return {
    engines: engines.map((engine) => engine.game),
    archetypes: [...archetypes].sort(),
    platforms,
  };
}

export async function readGraphicsFiles(root: URL): Promise<Set<string>> {
  const names = new Set<string>();
  try {
    for await (
      const entry of Deno.readDir(new URL(`${gamesDirectory}/`, root))
    ) {
      if (entry.isFile) names.add(entry.name);
    }
  } catch (error) {
    if (!(error instanceof Deno.errors.NotFound)) throw error;
  }
  return names;
}

export type GameCoverageGap =
  | { kind: "manual"; gameId: string; path: string; reason: string }
  | {
    kind: "pack";
    gameId: string;
    platform: GamePlatform;
    path: string;
    reason: string;
  };

export interface CoverageCount {
  complete: number;
  expected: number;
}

export async function buildGameCoverageReport(root: URL, games: GameType[]) {
  const manuals: CoverageCount = {
    complete: games.length,
    expected: games.length,
  };
  const platforms = gamePlatforms.map((platform) => {
    const expected = games.filter((game) =>
      game.platforms.includes(platform)
    ).length;
    return { platform, complete: expected, expected };
  });
  const packs: CoverageCount = {
    complete: platforms.reduce((sum, item) => sum + item.expected, 0),
    expected: platforms.reduce((sum, item) => sum + item.expected, 0),
  };
  const gaps: GameCoverageGap[] = [];
  for await (const gap of findGameCoverageGaps(root, games)) {
    gaps.push(gap);
    if (gap.kind === "manual") {
      manuals.complete--;
    } else {
      packs.complete--;
      platforms[gamePlatforms.indexOf(gap.platform)].complete--;
    }
  }
  const graphics = buildGraphicsReport(games, await readGraphicsFiles(root));
  return { manuals, packs, platforms, graphics, gaps };
}

export async function* findGameCoverageGaps(
  root: URL,
  games: GameType[],
): AsyncGenerator<GameCoverageGap> {
  for (const game of games) {
    const manualPath = `docs/games/types/${game.id}.md`;
    const manual = await readOptionalText(new URL(manualPath, root));
    if (!manual?.trim()) {
      yield {
        kind: "manual",
        gameId: game.id,
        path: manualPath,
        reason: "Missing type manual",
      };
    } else if (!hasManualContent(manual, game.name)) {
      yield {
        kind: "manual",
        gameId: game.id,
        path: manualPath,
        reason: "Expected the game title and manual text",
      };
    }

    for (const platform of game.platforms) {
      const packPath = `tutorial/games/${game.id}/${platform}/pack.json`;
      const packUrl = new URL(packPath, root);
      const contents = await readOptionalText(packUrl);
      if (contents === undefined) {
        yield {
          kind: "pack",
          gameId: game.id,
          platform,
          path: packPath,
          reason: "Missing example pack",
        };
        continue;
      }
      const problem = await checkPack(contents, packUrl, game, platform);
      if (problem) {
        yield {
          kind: "pack",
          gameId: game.id,
          platform,
          path: packPath,
          reason: problem,
        };
      }
    }
  }
}

function hasManualContent(contents: string, title: string): boolean {
  const [heading, ...body] = contents.replace(/<!--[^]*?-->/g, "").trim().split(
    /\r?\n/,
  );
  return heading.replace(/^#\s+/, "").trim().toLowerCase() ===
      title.toLowerCase() &&
    heading.startsWith("# ") &&
    body.some((line) => /[\p{L}\p{N}]/u.test(line) && !/^\s*#/.test(line));
}

async function readOptionalText(url: URL): Promise<string | undefined> {
  try {
    return await Deno.readTextFile(url);
  } catch (error) {
    if (!(error instanceof Deno.errors.NotFound)) throw error;
  }
}

const assetPath = /^(?:[a-z0-9_-]+\/)*[a-z0-9_-]+(?:\.[a-z0-9_-]+)*$/i;

async function checkPack(
  contents: string,
  url: URL,
  game: GameType,
  platform: GamePlatform,
): Promise<string | undefined> {
  let pack;
  try {
    pack = JSON.parse(contents);
  } catch {
    return "Invalid pack JSON";
  }
  if (
    pack?.version !== 1 || pack.gameType !== game.id ||
    pack.archetype !== game.archetype || pack.platform !== platform
  ) {
    return "Pack version, game type, archetype or platform does not match";
  }
  if (
    !Array.isArray(pack.files) || pack.files.length === 0 ||
    !pack.files.every((path: unknown) =>
      typeof path === "string" && assetPath.test(path) &&
      path.toLowerCase() !== "pack.json"
    )
  ) {
    return "Pack must list its data files with relative paths";
  }
  for (const path of pack.files) {
    try {
      const file = await Deno.stat(new URL(path, url));
      if (!file.isFile || file.size === 0) {
        return `Empty or invalid data file: ${path}`;
      }
    } catch (error) {
      if (!(error instanceof Deno.errors.NotFound)) throw error;
      return `Missing data file: ${path}`;
    }
  }
}
