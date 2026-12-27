// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { browserEdits } from "./browser-edits.mjs";

test("the site's files are asked for beside the host, and not from a cache", async context => {
  const asked = [];
  context.mock.method(globalThis, "fetch", async (url, options) => {
    asked.push([String(url), options]);
    return new Response('[{"name":"App.wasm"}]');
  });
  assert.deepEqual(await browserEdits.listFiles("https://example.test/app/netwasm.page.mjs"), [{ name: "App.wasm" }]);
  assert.deepEqual(asked, [["https://example.test/app/startup.json", { cache: "no-store" }]]);
});

test("an edit waits for what prepares for it", async () => {
  const target = new EventTarget();
  globalThis.addEventListener = target.addEventListener.bind(target);
  try {
    const prepared = Promise.resolve("ready");
    browserEdits.onEdit(() => prepared);
    const edit = Object.assign(new Event("netwasm-hot-reload-hosts"), { pending: [] });
    target.dispatchEvent(edit);
    assert.deepEqual(await Promise.all(edit.pending), ["ready"]);
  } finally {
    delete globalThis.addEventListener;
  }
});

test("the development server's script says whether it can bring a program to the newest build", async () => {
  const target = new EventTarget();
  globalThis.dispatchEvent = target.dispatchEvent.bind(target);
  try {
    // Nothing answers in a page without the script.
    assert.equal(await browserEdits.takesLoadPatch("App.wasm"), false);
    let answer = true;
    target.addEventListener("netwasm-hot-reload-start", ({ program, pending }) => {
      assert.equal(program, "App.wasm");
      pending.push(Promise.resolve(answer));
    });
    assert.equal(await browserEdits.takesLoadPatch("App.wasm"), true);
    answer = false;
    assert.equal(await browserEdits.takesLoadPatch("App.wasm"), false);
  } finally {
    delete globalThis.dispatchEvent;
  }
});
