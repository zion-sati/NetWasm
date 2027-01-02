// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { createNoModules } from "./host-no-modules.mjs";
import { createProgramModules } from "./host-program-modules.mjs";

const open = () => true;
const turn = () => new Promise(resolve => setImmediate(resolve));

test("a program gets the build's modules and the application's", () => {
  const bind = createProgramModules({ app: { f: () => 1 } });
  assert.deepEqual(Object.keys(bind({}, open)), ["app"]);
  const bound = bind({ modules: { late: { g: () => 2 } } }, open);
  assert.deepEqual([bound.app.f(), bound.late.g()], [1, 2]);
  assert.ok(Object.isFrozen(bound));
  assert.deepEqual(Object.keys(bind({ modules: null }, open)), ["app"]);
  assert.throws(() => bind({ modules: { app: {} } }, open), /bundled and also supplied/u);
  assert.throws(() => createProgramModules({ app: 1 }), /bundled page module 'app' must be a module namespace/u);
});

test("notifications go to onNotification while the program is open, or where the host sends them", async () => {
  const modules = { app: { createWorkerImports: notify => ({ tell: value => notify("told", [value]) }) } };
  const received = [];
  let isOpen = true;
  const bound = createProgramModules(modules)({ onNotification: value => { received.push(value); } }, () => isOpen);
  bound.app.tell(1);
  isOpen = false;
  bound.app.tell(2);
  await turn();
  assert.deepEqual(received, [{ operation: "told", arguments: [1] }]);

  const sent = [];
  createProgramModules(modules, (...given) => sent.push(given))({}, () => false).app.tell(3);
  assert.deepEqual(sent, [["told", [3]]]);
});

test("a program without modules gets none, and refuses what any other does", () => {
  const plain = createProgramModules({});
  const none = createNoModules({}, () => assert.fail("nothing notifies"));
  for (const given of [undefined, null, {}, { app: { f() {} } }, { app: Object.create(null) }]) {
    assert.doesNotThrow(() => plain({ modules: given }, open));
    assert.deepEqual(none({ modules: given }, open), {});
  }
  class Modules { app = {}; }
  for (const given of [1, "app", [], () => {}, new Modules(), { app: null }, { app: 1 }, { app() {} }, { [Symbol("app")]: {} },
    { get app() { return {}; } }]) {
    let refusal;
    assert.throws(() => plain({ modules: given }, open), error => { refusal = error; return error instanceof TypeError; });
    assert.throws(() => none({ modules: given }, open), { name: "TypeError", message: refusal.message });
  }
});
