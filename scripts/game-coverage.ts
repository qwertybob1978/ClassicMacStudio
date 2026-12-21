import {
  buildGameCoverageReport,
  readArchetypes,
  readGameTypes,
} from "./lib/game-coverage.ts";

const args = new Set(Deno.args);
if (
  [...args].some((arg) => !["--check", "--summary", "--json"].includes(arg)) ||
  (args.has("--summary") && args.has("--json"))
) {
  console.error(
    "Usage: deno task game:coverage [--check] [--summary | --json]",
  );
  Deno.exit(2);
}

const root = new URL("../", import.meta.url);
const [mapping, coverageDoc] = await Promise.all([
  Deno.readTextFile(new URL("docs/game-type-mapping.csv", root)),
  Deno.readTextFile(new URL("docs/game-type-coverage.md", root)),
]);
const games = readGameTypes(mapping, readArchetypes(coverageDoc));
const report = await buildGameCoverageReport(root, games);
if (args.has("--json")) {
  console.log(JSON.stringify(report, null, 2));
} else {
  if (!args.has("--summary")) {
    for (const gap of report.gaps) console.log(`${gap.path}: ${gap.reason}`);
  }
  console.log(
    `Type manuals: ${report.manuals.complete}/${report.manuals.expected}`,
  );
  console.log(
    `Example data packs: ${report.packs.complete}/${report.packs.expected}`,
  );
  for (const item of report.platforms) {
    console.log(`  ${item.platform}: ${item.complete}/${item.expected}`);
  }
}
if (args.has("--check") && report.gaps.length) Deno.exit(1);
