// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { run } from "./browser/BrowserTimeZone.mjs";

function check(condition, label) {
  if (!condition) throw new Error(label);
}

async function zone(runner, TZ, stderr) {
  const lines = [];
  const outcome = await runner({ environment: { TZ }, stdout: line => lines.push(line), ...(stderr ? { stderr } : {}) });
  return { outcome, output: lines.join("\n") };
}

const result = document.querySelector("#result");
try {
  document.body.dataset.testCase = "selected";
  const melbourne = await zone(run, "Australia/Melbourne");
  check(melbourne.outcome.exitCode === 0, `Selected zone failed: ${JSON.stringify(melbourne.outcome)}`);
  check(melbourne.output === "Australia/Melbourne 2026-01-15 11:00", `Melbourne output: ${melbourne.output}`);
  const newYork = await zone(run, "America/New_York");
  check(newYork.output === "America/New_York 2026-01-14 19:00", `New York output: ${newYork.output}`);

  document.body.dataset.testCase = "utc";
  const utc = await zone(run, "UTC");
  check(utc.outcome.exitCode === 0 && utc.output.endsWith("2026-01-15 00:00"), `UTC output: ${utc.output}`);

  // A zone the project did not select is UTC, as on desktop .NET when TZ names a zone it cannot read.
  document.body.dataset.testCase = "unselected";
  const tokyo = await zone(run, "Asia/Tokyo");
  check(tokyo.outcome.exitCode === 0 && tokyo.output === "UTC 2026-01-15 00:00",
    `Unselected zone output: ${JSON.stringify(tokyo)}`);

  // The same deployment from another path: the server alters only its sidecar, which is mounted for every TZ, so
  // the host rejects it before managed code runs whatever the zone.
  document.body.dataset.testCase = "tampered";
  const copy = await import("./tampered/browser/BrowserTimeZone.mjs");
  for (const timeZone of ["Australia/Melbourne", "UTC"]) {
    const tampered = await zone(copy.run, timeZone);
    check(tampered.outcome.primaryFailure !== null && tampered.output === "",
      `Tampered sidecar was accepted under ${timeZone}: ${JSON.stringify(tampered.outcome)}`);
  }

  // The same deployment again, served without the type-symbols file its manifest lists (#390): the program runs as
  // it does with the file, and the page requests the missing file once. A Debug build says on stderr what it skipped
  // and a Release build says nothing.
  document.body.dataset.testCase = "absent";
  const bare = await import("./absent/browser/BrowserTimeZone.mjs");
  const notices = [];
  const absent = await zone(bare.run, "Australia/Melbourne", line => notices.push(line));
  check(absent.outcome.exitCode === 0 && absent.output === "Australia/Melbourne 2026-01-15 11:00",
    `Without its type-symbols file: ${JSON.stringify(absent)}`);
  check(notices.length <= 1 && notices.every(line =>
    /^NetWasm: skipped \/netwasm-sidecars\/\S+\.type-symbols \(.+\); type names read as type#<id>\.$/u.test(line)),
  `Without its type-symbols file, stderr: ${JSON.stringify(notices)}`);

  result.textContent = "passed";
  document.body.dataset.state = "passed";
} catch (error) {
  result.textContent = describe(error);
  document.body.dataset.state = "failed";
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
