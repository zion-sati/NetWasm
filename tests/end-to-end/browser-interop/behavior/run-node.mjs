// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// node --expose-gc run-node.mjs <module>: runs the behavior cases in Node.js, on HostBehavior.node.mjs or, for
// HostBehavior.host.mjs, on a custom host.
import { readFile } from "node:fs/promises";
import { createServer } from "node:http";
import { dirname, join } from "node:path";
import { pathToFileURL } from "node:url";
import { setTimeout as delay } from "node:timers/promises";
import { runCases } from "./cases.mjs";
import { createHttpCaseServer } from "./http-server.mjs";
import { createOpener } from "./load.mjs";

const path = process.argv[2];
const host = await import(pathToFileURL(path).href);
// The published site has the modules this build of the app expects.
const { modules } = await import(pathToFileURL(join(dirname(path), "..", "given-modules.mjs")).href);
const open = host.open ?? createOpener(host, "HostBehavior.wasm", name => readFile(join(dirname(path), name)));
const collect = globalThis.gc && (async () => { for (let i = 0; i < 3; i++) { await delay(1); globalThis.gc(); } });
const server = createServer(createHttpCaseServer());
await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
const { count, problems, skipped } = await runCases({
  collect, files: host, modules, open, server: `http://127.0.0.1:${server.address().port}/http/`,
});
for (const line of skipped) console.log(`left out: ${line}`);
for (const line of problems) console.error(`FAILED ${line}`);
console.log(`${count - problems.length - skipped.length} of ${count} cases passed`);
process.exit(problems.length === 0 ? 0 : 1);
