// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { collectingErrors } from "./host-command.test-support.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";
import { createProjectModules, withProjectModules } from "./project-modules.mjs";

const title = () => "title";

test("a program gets its project's modules", async () => {
  const modules = await createProjectModules({ app: async () => ({ title }), other: async () => ({ version: 2 }) })({});
  assert.deepEqual(modules, { app: { title }, other: { version: 2 } });
  assert.equal(Object.isFrozen(modules), true);
});

test("a module may make its functions for the program", async () => {
  let notify;
  const app = { createWorkerImports(given) { notify = given; return { title }; } };
  assert.deepEqual(await createProjectModules({ app: async () => app })({}), { app: { title } });
  assert.equal(notify("anything"), undefined);
});

test("a module the run provides comes first", async () => {
  const provided = { app: { title } };
  const modules = await createProjectModules({ app: () => assert.fail("loaded"), other: async () => ({ title }) })(provided);
  assert.equal(modules.app, provided.app);
  assert.deepEqual(Object.keys(modules).sort(), ["app", "other"]);
});

test("a module that fails to load is named", async () => {
  const cause = new ReferenceError("document is not defined");
  await assert.rejects(createProjectModules({ app: async () => { throw cause; } })({}), error =>
    error instanceof NetWasmHostError && error.cause === cause
      && error.message === "The JavaScript module 'app' could not be loaded: ReferenceError: document is not defined");
});

const prepareInterop = () => ({ modules: { app: { title } }, output: "reports" });

test("a strategy gets the project's modules beside the run's", async () => {
  const strategy = withProjectModules(async execution => execution, createProjectModules({ own: async () => ({ title }) }));
  const { prepareInterop: prepare, signal } = await strategy({ prepareInterop, signal: "signal" });
  assert.deepEqual(prepare({}), { modules: { app: { title }, own: { title } }, output: "reports" });
  assert.equal(signal, "signal");
});

test("a run whose module fails to load ends before its strategy", async () => {
  const strategy = withProjectModules(() => assert.fail("ran"), async () => { throw new Error("no page"); });
  const { result, errors } = await collectingErrors(() => strategy({ prepareInterop }));
  assert.deepEqual([result.completionKind, result.primaryFailure.code, result.primaryFailure.detail],
    ["hostFailure", "host.modules", "Error: no page"]);
  assert.equal(errors.length, 1);
});
