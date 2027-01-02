// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Runs the cases on the app's custom host: run-node.mjs <App.host.mjs>.

import { readFile } from "node:fs/promises";
import { createServer } from "node:http";
import { dirname, join } from "node:path";
import { pathToFileURL } from "node:url";
import { createHttpCaseServer } from "../behavior/http-server.mjs";
import { runCases } from "./cases.mjs";

const path = process.argv[2];
const { createHost } = await import(pathToFileURL(path).href);
const read = name => readFile(join(dirname(path), name));
const module = await WebAssembly.compile(await read("ShimApp.wasm"));
const server = createServer(createHttpCaseServer());
await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
const problems = await runCases(() => createHost(module, { readFile: file => read(file.name) }),
  `http://127.0.0.1:${server.address().port}/http/`);
for (const line of problems) console.error(`FAILED ${line}`);
console.log(problems.length === 0 ? "passed" : `${problems.length} cases failed`);
process.exit(problems.length === 0 ? 0 : 1);
