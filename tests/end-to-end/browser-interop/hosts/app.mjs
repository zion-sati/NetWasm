// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { open } from "./browser/BrowserHosts.mjs";
import { createWorker } from "./browser/BrowserHosts.worker-client.mjs";

function check(condition, label) {
  if (!condition) throw new Error(label);
}

const result = document.querySelector("#result");
const notifications = { page: [], worker: [] };
let page;
let worker;
try {
  page = await open({ onNotification: value => notifications.page.push(value.arguments[0]) });
  worker = await createWorker({ onNotification: value => notifications.worker.push(value.arguments[0]) });
  // The page returns values directly; the worker returns Promises of the same values.
  const pageResults = [page.twice(21), page.label(7), page.sum(Int32Array.of(1, 2, 39)), await page.later("x")];
  const workerResults = [await worker.twice(21), await worker.label(7),
    await worker.sum(Int32Array.of(1, 2, 39)), await worker.later("x")];
  check(JSON.stringify(pageResults.map(String)) === JSON.stringify(["42", "#7", "42", "5"]),
    `Page results differ: ${pageResults}`);
  check(JSON.stringify(workerResults.map(String)) === JSON.stringify(pageResults.map(String)),
    `Worker results differ: ${workerResults}`);
  await Promise.resolve();
  check(notifications.page.join() === "7" && notifications.worker.join() === "7",
    "Notifications differ between hosts.");
  // An awaited import's continuation runs inside the promise's reaction, so one IndexedDB transaction stays open
  // across awaited requests in each host (separate databases, one origin).
  const transactions = [await page.transactions("netwasm-hosts-page"),
    await worker.transactions("netwasm-hosts-worker")];
  const transactionsPassed =
    "one transaction across awaits; a batch's Task.Yield and Task.Delay ended one; continuation before a later reaction";
  check(transactions.every(value => value === transactionsPassed),
    `IndexedDB transactions differ: ${transactions.join(" | ")}`);
  // Queued work runs in batches of up to 30 ms, so a Task.Yield loop and a Task.Run chain each let a timer run.
  const timerLoops = [await page.yieldLoop(), await worker.yieldLoop(), await page.taskRunChain(),
    await worker.taskRunChain()];
  check(timerLoops.every(value => value > 0), `Timer loops: ${timerLoops.join(" | ")}`);
  // Issue #216: each page call collected, twice with the event loop's turn after it, once the
  // module had finalization. Calls that allocate nothing must leave collection to allocation.
  check(page.finalizes() === 1, "The module's finalizer did not run.");
  const collections = page.collections();
  for (let i = 0; i < 10_000; i++) page.twice(i);
  const collected = page.collections() - collections;
  check(collected < 100, `10,000 twice() calls collected ${collected} times.`);
  // Report the cost of one int(int) call on each host (median of five runs).
  const median = values => values.sort((a, b) => a - b)[2];
  const pageRuns = [];
  const workerRuns = [];
  for (let run = 0; run < 5; run++) {
    let start = performance.now();
    for (let i = 0; i < 20_000; i++) page.twice(i);
    pageRuns.push((performance.now() - start) * 1000 / 20_000);
    start = performance.now();
    for (let i = 0; i < 500; i++) await worker.twice(i);
    workerRuns.push((performance.now() - start) * 1000 / 500);
  }
  document.body.dataset.metrics = JSON.stringify({
    pageMicrosecondsPerCall: median(pageRuns),
    workerMicrosecondsPerCall: median(workerRuns),
  });
  // A call stack that ran out stops the module halfway: the caller gets the engine's error, and the module takes no
  // further call, in either host. The instances above are others and go on.
  const engineError = /Maximum call stack size exceeded|too much recursion/u;
  const attempt = async call => {
    try { return `returned ${await call()}`; } catch (error) { return `${error?.name}: ${error?.message}`; }
  };
  const crashedPage = await open();
  let failed = false;
  crashedPage.failure.then(() => { failed = true; });
  const pageOverflow = await attempt(() => crashedPage.overflow(0));
  await Promise.resolve();
  check(engineError.test(pageOverflow), `The page's overflow: ${pageOverflow}`);
  check(failed, "The page's failure did not settle after an overflow.");
  const pageAfter = await attempt(() => crashedPage.descending());
  check(pageAfter.startsWith("NetWasmHostError"), `The page after an overflow: ${pageAfter}`);
  const crashedWorker = await createWorker();
  const workerOverflow = await attempt(() => crashedWorker.overflow(0));
  check(engineError.test(workerOverflow), `The worker's overflow: ${workerOverflow}`);
  const workerAfter = await attempt(() => crashedWorker.descending());
  check(!workerAfter.startsWith("returned"), `The worker after an overflow: ${workerAfter}`);
  crashedWorker.terminate();
  // The program's own exit ends its instance in a worker as on the page: the call, a call that waited and a later call
  // all learn the exit code. The behavior fixture has the page's cases.
  const exitCode = async call => {
    try { return `returned ${await call()}`; } catch (error) { return error?.exitCode; }
  };
  const exits = [[app => app.exit(3), 3], [app => app.exit(0), 0], [app => app.exitLater(4), 4], [app => app.failFast(), 134]];
  for (const [end, code] of exits) {
    const lines = [];
    const ended = await createWorker({ stderr: line => lines.push(line) });
    const waiting = exitCode(() => ended.never());
    const codes = [await exitCode(() => end(ended)), await waiting, await exitCode(() => ended.twice(1))];
    check(codes.every(value => value === code), `The worker's exit with ${code}: ${codes.join(" | ")}`);
    check(lines.join() === (code === 134 ? "Process terminated.,hosts fail fast" : ""),
      `The worker's output before its exit with ${code}: ${lines}`);
    ended.terminate();
  }
  check(page.twice(21) === 42 && await worker.twice(21) === 42, "Another instance's crash reached this one.");
  await page.close();
  await worker.dispose();
  result.textContent = "passed";
  document.body.dataset.state = "passed";
} catch (error) {
  await page?.close().catch(() => {});
  worker?.terminate();
  result.textContent = describe(error);
  document.body.dataset.state = "failed";
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
