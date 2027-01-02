// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// What a program sees whose WASI functions are the npm package's. `server` is the address http-server.mjs answers below.

export const cases = {
  "C# reads the package's clocks": async app => {
    check(Math.abs(app.time() - Date.now()) < 60_000, "The time is not the clock's.");
    check(await app.wait(5), "Task.Delay ended early.");
  },
  "C# gets the package's random numbers": app => check(app.unique() !== app.unique(), "Two GUIDs are the same."),
  "C# writes through the package": async app => {
    app.write("caf\u00e9");
    for (let i = 0; i < 100 && !globalThis.shimOutput.endsWith("\n"); i++) await new Promise(resolve => setTimeout(resolve, 1));
    equal(globalThis.shimOutput, "caf\u00e9\n", "the output");
  },
  "HttpClient sends through the package": async (app, server) => {
    equal(await app.send("GET", `${server}echo`, ""), "200 why ", "a request without a body");
    const text = "caf\u00e9".repeat(5_000);
    check(await app.send("POST", `${server}echo`, text) === `200 why ${text}`, "The body came back changed.");
    if (await reportsBrokenConnections(server)) {
      equal(await app.refuse(`${server}broken`), "refused", "a connection that breaks off");
    }
    equal(await app.send("GET", `${server}echo`, ""), "200 why ", "a request after it");
  },
  "C# is refused the package's files": async app => {
    equal(await app.read("/notes.txt"), "refused", "a file");
    check(app.unique() !== app.unique(), "Two GUIDs are the same.");
  },
};

export async function runCases(open, server) {
  const problems = [];
  for (const [name, run] of Object.entries(cases)) {
    const app = await open();
    try {
      await run(app, server);
      await app.close();
    } catch (error) {
      problems.push(`${name}: ${error?.stack?.includes(error.message) ? error.stack : `${error}\n${error?.stack}`}`);
    }
  }
  return problems;
}

// WebKit on Windows can keep the page waiting for ever, and C# learns of it no other way.
async function reportsBrokenConnections(server) {
  const silent = new Promise(resolve => setTimeout(resolve, 5_000, false));
  return Promise.race([fetch(`${server}broken`).then(() => true, () => true), silent]);
}

function check(condition, message) { if (!condition) throw new Error(message); }

const equal = (actual, expected, what) => check(actual === expected, `${what}: ${String(actual)}, expected ${String(expected)}`);
