// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { createWorker, mount, unmount } from "./browser/BrowserWorker.worker-client.mjs";
import { checkInteropCells } from "./check-cells.mjs";

function check(condition, label) {
  if (!condition) throw new Error(label);
}

async function rejection(call) {
  try { await call(); } catch (error) { return error; }
  throw new Error("Expected rejected operation.");
}

const result = document.querySelector("#result");
const debug = new URL(location.href).searchParams.get("profile") === "Debug";
function checkPayload(error, message) {
  check(error.message === message, "Managed failure message was lost.");
  check(error.managed?.message === message, "Managed payload message was lost.");
  check(error.managed?.typeId > 0, "Managed exception type was lost.");
  check(error.managed?.typeName === "System.FormatException", "Managed exception type was lost.");
  if (debug) {
    check(error.managed?.stackTrace?.includes("WorkerExports"), "Managed stack frames were lost.");
    check(/Program\.cs:line \d+/.test(error.managed.stackTrace), "Managed source location was lost.");
  }
}
let first;
let second;
try {
  first = await createWorker({ onNotification({ operation, arguments: values }) {
    check(operation === "progress", "Unexpected notification.");
    document.querySelector("#progress").textContent = String(values[0]);
  } });
  second = await createWorker();
  const runtime = await (await fetch(new URL("./browser/BrowserWorker.worker.mjs", import.meta.url))).text();
  check(!runtime.includes("netwasm-fixture-optional-feature"), "An unused declared module was bundled.");
  check(await first.add(10) === 10 && await second.add(1) === 1, "Instances share state.");
  check(await first.task(41) === 42, "Task result mismatch.");
  check(document.querySelector("#progress").textContent === "41", "Notification did not reach page.");
  check(await first.valueTask(40) === 42, "ValueTask result mismatch.");
  const error = await rejection(() => first.fail());
  document.body.dataset.testCase = "fail";
  checkPayload(error, "worker-probe");
  // A FormatException given no message keeps its type's default, as on
  // desktop .NET; the transport carries it like any other, and an explicitly
  // empty message stays empty.
  const defaultMessage = await first.defaultFormatMessage();
  check(typeof defaultMessage === "string" && defaultMessage.length > 0, "Default message mismatch.");
  for (const operation of ["failTask", "failValueTask", "failValueTaskResult"]) {
    for (const [kind, supplied] of [[0, ""], [1, "Unicode Ω 😀"], [2, "call-specific"], [5, defaultMessage]]) {
      document.body.dataset.testCase = `${operation}-${kind}`;
      checkPayload(await rejection(() => first[operation](kind)), supplied);
    }
  }
  // A null stored message stays null in the payload, and the public error
  // falls back to the type's name.
  document.body.dataset.testCase = "failWithoutMessage";
  const bare = await rejection(() => first.failWithoutMessage());
  check(bare.managed?.message === null, "A null managed message was not kept.");
  check(bare.managed?.typeName === "System.Exception", "Managed exception type was lost.");
  check(bare.message === "System.Exception", "A null message did not fall back to the type name.");
  const overlapping = await Promise.all([
    rejection(() => first.failTask(3)),
    rejection(() => second.failValueTask(4)),
  ]);
  checkPayload(overlapping[0], "first instance");
  checkPayload(overlapping[1], "second instance");
  check(await first.add(32) === 42, "Failed export poisoned the session.");
  document.body.dataset.testCase = "concurrent";
  const waiting = first.waitForRelease();
  await first.release(41);
  check(await waiting === 42, "A call could not start while another awaited.");
  const counting = first.countUntilStopped();
  await first.stop();
  check(await counting >= 1, "A running job could not be stopped through another export.");
  document.body.dataset.testCase = "async-results";
  check(await first.describe("x") === "worker:x", "Task<string> worker result failed.");
  const halves = await first.halves(Int32Array.of(2, 5));
  check(halves instanceof Float64Array && halves[0] === 1 && halves[1] === 2.5,
    "ValueTask<double[]> worker result failed.");
  await checkInteropCells(first, check);
  // Code splitting: the same reports either way; a split build's deployment lists the reports piece, and only it.
  document.body.dataset.testCase = "split";
  const manifest = await (await fetch("./browser/deployment.json")).json();
  const pieces = manifest.artifacts.filter(artifact => artifact.role === "lazy-piece")
    .map(artifact => artifact.relativePath);
  const split = await first.isSplit();
  document.body.dataset.metrics = JSON.stringify({ split });
  check(pieces.join() === (split ? "BrowserWorker.reports.lazy.wasm" : ""),
    `The deployment lists the pieces ${pieces.join()} for a build that ${split ? "splits" : "does not split"}.`);
  const reports = await first.openReports(4);
  check(reports === "area=16;describe=report Quarterly 2026;perimeter=16;scaled=13;fail=4:report 4;boxes=10000;guard=9;made=1",
    `Reports gave ${reports}`);
  // From a worker the original error arrives as the worker's failure, with its message, not as a managed failure.
  document.body.dataset.testCase = "export-js-error";
  const exportError = await rejection(() => first.failingExport("rejectError"));
  check(exportError.message === "gone" && exportError.managed === null,
    `An export's JSException reached the page as ${exportError?.category}: ${exportError?.message}.`);
  document.body.dataset.testCase = "sync-export-js-error";
  const syncExportError = await rejection(() => first.failingSyncExport("syncDom"));
  check(syncExportError.message === "denied" && syncExportError.managed === null,
    `A sync export's JSException reached the page as ${syncExportError?.category}: ${syncExportError?.message}.`);
  // What the page mounts reaches the workers it has and those it creates later.
  document.body.dataset.testCase = "mounts";
  await mount("/notes/today.txt", new Blob(["from the page"]));
  check(await first.readFile("/notes/today.txt") === "from the page", "A mount did not reach a worker.");
  const third = await createWorker({ environment: { MODE: "third" }, stdout: () => {} });
  check(await third.readFile("/notes/today.txt") === "from the page", "A mount did not reach a later worker.");
  await third.dispose();
  await unmount("/notes/today.txt");
  check(await first.readFile("/notes/today.txt") === "none", "An unmounted file stayed in a worker.");
  const draining = first.task(41);
  await first.dispose();
  check(await draining === 42, "Graceful disposal did not drain the pending call.");
  await rejection(() => first.add(1));
  check(await second.add(41) === 42, "Disposal affected another instance.");
  document.body.dataset.testCase = "abandon";
  const abandon = new AbortController();
  const abandoned = second.pending({ signal: abandon.signal });
  abandon.abort();
  check((await rejection(() => abandoned)).name === "AbortError", "Aborting a call did not reject it.");
  check(await second.add(0) === 42, "An abandoned call held back later calls.");
  const pending = second.pending().then(() => false, () => true);
  second.terminate();
  check(await pending, "Termination did not reject the pending call.");
  await rejection(() => second.add(1));
  await second.dispose();
  result.textContent = "passed";
  document.body.dataset.state = "passed";
} catch (error) {
  first?.terminate();
  second?.terminate();
  result.textContent = describe(error);
  document.body.dataset.state = "failed";
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
