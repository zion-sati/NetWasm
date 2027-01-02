// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { mount, run, unmount } from "./browser/CommandRuns.mjs";

const result = document.querySelector("#result");
const assertEqual = (actual, expected, label) => {
  const [is, should] = [actual, expected].map(value => JSON.stringify(value));
  if (is !== should) throw new Error(`${label}: ${is} instead of ${should}`);
};

// One run with its lines, each marked with the stream it came from.
async function capture(options) {
  const lines = [];
  const outcome = await run({
    stderr: line => lines.push(`err ${line}`), stdout: line => lines.push(`out ${line}`), ...options,
  });
  return { ...outcome, lines };
}
async function assertExit(options, exitCode, lines) {
  const outcome = await capture(options);
  assertEqual([outcome.completionKind, outcome.exitCode, outcome.lines], ["normal", exitCode, lines],
    options.arguments?.[0] ?? "no arguments");
}
// What a failure writes to the console is part of it here; run-browser.mjs fails a page that writes errors itself.
async function withConsoleErrors(action) {
  const { error } = console;
  const errors = [];
  console.error = (...values) => errors.push(values);
  try { return { ...await action(), errors }; } finally { console.error = error; }
}

try {
  await assertExit({}, 0, ["out no arguments"]);
  await assertExit({ arguments: ["describe", "a b", "ü"], environment: { FROM_PAGE: "given" } }, 42,
    ["out describe|a b|ü built given", "err to standard error", "out unfinished line"]);
  await assertExit({ arguments: ["call-back"] }, 22, []);
  await assertExit({ arguments: ["input"] }, 0, []);
  await assertExit({ arguments: ["exit"] }, 5, []);

  await mount("/data/picked.txt", new Blob(["picked by the page"]));
  await assertExit({ arguments: ["read", "/data/picked.txt"] }, 0, ["out picked by the page"]);
  unmount("/data/picked.txt");

  const thrown = await withConsoleErrors(() => capture({ arguments: ["throw"] }));
  assertEqual([thrown.completionKind, thrown.exitCode, thrown.primaryFailure.code, thrown.errors],
    ["managedFailure", null, "managed.failure", []], "throw");
  if (!thrown.lines.some(line => line.startsWith("err ") && line.includes("thrown on purpose"))
      || !thrown.lines.some(line => line.includes("System.InvalidOperationException"))) {
    throw new Error(`throw reported ${JSON.stringify(thrown.lines)}`);
  }

  // Too deep a recursion ends the run, not the page, and the next run starts anew.
  const deep = await withConsoleErrors(() => capture({ arguments: ["recurse"] }));
  assertEqual([deep.completionKind, deep.primaryFailure.code, deep.errors.length], ["hostFailure", "host.stack-exhausted", 1], "recurse");

  const aborted = await capture({ signal: AbortSignal.abort() });
  assertEqual([aborted.completionKind, aborted.lines], ["callerCancellation", []], "abort");

  // Runs at one time are programs of their own.
  const both = await Promise.all(["one", "two"].map(name => capture({ arguments: ["describe", name], environment: { FROM_PAGE: name } })));
  assertEqual(both.map(({ lines }) => lines[0]), ["out describe|one built one", "out describe|two built two"], "two runs");

  let refused = false;
  try { await run({ argument: ["misspelled"] }); } catch (error) { refused = error instanceof TypeError; }
  assertEqual(refused, true, "an unknown option");
  result.textContent = "passed";
  document.body.dataset.state = "passed";
} catch (error) {
  result.textContent = `${error}\n${error?.stack ?? ""}`;
  document.body.dataset.state = "failed";
}
