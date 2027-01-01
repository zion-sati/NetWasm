// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createHostCollection } from "./host-collection.mjs";

// Runs the timers by hand, and gives what the session was asked for.
function watch(context) {
  const timers = [];
  context.mock.method(globalThis, "setTimeout", (callback, delay) => { timers.push({ callback, delay }); return timers.length; });
  const asked = [];
  let end;
  const session = {
    collectWhenIdle: () => { asked.push("idle"); return false; },
    collectWhenQuiet: () => { asked.push("quiet"); return 0; },
    failure: new Promise(resolve => { end = resolve; }),
  };
  return { asked, end, moduleRan: createHostCollection(session), timers };
}

test("a session is asked for a collection when its host is idle, and again when it stays quiet", context => {
  const { asked, moduleRan, timers } = watch(context);
  assert.equal(timers.length, 0);
  moduleRan();
  assert.deepEqual(timers.map(timer => timer.delay).sort((a, b) => a - b), [200, 1000]);
  for (const { callback } of [...timers].sort((a, b) => a.delay - b.delay)) callback();
  assert.deepEqual(asked, ["idle", "quiet"]);
});

test("a browser page's own idle time is used", context => {
  const requests = [];
  globalThis.requestIdleCallback = callback => { requests.push(callback); };
  context.after(() => { delete globalThis.requestIdleCallback; });
  const { asked, moduleRan, timers } = watch(context);
  moduleRan();
  assert.deepEqual(timers.map(timer => timer.delay), [1000]);
  requests[0]();
  assert.deepEqual(asked, ["idle"]);
});

test("a session that ended is asked for nothing", async context => {
  const { asked, end, moduleRan, timers } = watch(context);
  moduleRan();
  end(null);
  await Promise.resolve();
  for (const { callback } of timers) callback();
  moduleRan();
  assert.equal(timers.length, 2);
  assert.deepEqual(asked, []);
});
