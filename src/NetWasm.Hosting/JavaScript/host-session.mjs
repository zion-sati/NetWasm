// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// One open session of a generated host: starts the program, runs its event loop after each call, and ends it once, when
// JavaScript closes it, the program exits or a failure stops it.

import { createEventLoop } from "./host-event-loop.mjs";
import { createHostInstance } from "./host-instance.mjs";
import { createHostTurn } from "./host-turn.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

// `program` is the generated module's and `module` the compiled WebAssembly module. `options` are createHostInstance's,
// without the lifetime, which is this session's.
export async function openHostSession(program, module, options) {
  let state = "opening";
  let instance;
  let loop;
  // What ended the session, and the error its later calls get.
  let cause;
  let ended = null;
  let closing;
  let settleFailure;
  const failure = new Promise(resolve => { settleFailure = resolve; });

  const fail = reason => {
    if (ended !== null || state === "closed") return;
    loop?.stop();
    cause = reason;
    ended = reason instanceof NetWasmHostError ? reason : new NetWasmHostError("NetWasm export session failed", { cause });
    settleFailure(ended);
    // Its first failure remains the session's. A later close still reports what could not be released.
    if (state === "open") queueMicrotask(() => close().catch(() => {}));
  };
  const assertOpen = () => {
    if (ended !== null) throw ended;
    if (state === "closed") throw new NetWasmHostError("NetWasm export session is closed");
  };
  const lifetime = {
    assertAvailable() {
      assertOpen();
      if (state === "opening") throw new NetWasmHostError("NetWasm export session is not ready");
    },
    assertAsyncDeliveryAvailable: assertOpen,
    // JavaScript finished work the program waits for: its loop runs what that queued.
    observeAsyncCompletion(error) {
      if (error === undefined) loop?.turn();
      else fail(error);
    },
    observeAsyncFailure: fail,
    turn: () => loop.turn(),
  };

  const release = async () => {
    state = "closed";
    loop?.stop();
    const failures = [];
    for (const action of [() => instance?.drainTerminalReports(), () => instance?.close(cause)]) {
      try { await action(); } catch (error) { failures.push(error); }
    }
    return failures;
  };
  const close = () => closing ??= release().then(failures => {
    if (failures.length === 0) {
      settleFailure(null);
      return;
    }
    const error = new AggregateError(failures, "NetWasm export session cleanup failed");
    settleFailure(error);
    throw error;
  });

  // Tells the runtime's collector that the host is idle or quiet. Null for a runtime without the function.
  const collector = (collect, none, read) => collect === undefined ? null : () => {
    if (ended !== null || state !== "open") return none;
    try {
      return read(collect());
    } catch (error) {
      fail(error);
      return none;
    }
  };

  try {
    instance = createHostInstance(program, { ...options, lifetime });
    const running = await WebAssembly.instantiate(module, instance.imports);
    const { exports } = instance.bindInstance(running);
    const functions = running.exports;
    loop = createEventLoop({
      run: functions["netwasm.events.run"],
      resume: functions["netwasm.events.callback"],
      createTurn: createHostTurn,
      waits: instance.waits,
      onFailure: fail,
    });
    functions[program.initializeExport]();
    assertOpen();
    state = "open";
    loop.turn();
    return Object.freeze({
      close,
      collectWhenIdle: collector(functions.collect_when_idle, false, count => count !== 0),
      collectWhenQuiet: collector(functions.collect_when_quiet, 0, share => share),
      exports,
      failure,
    });
  } catch (error) {
    const failures = await release();
    settleFailure(ended);
    if (failures.length === 0) throw error;
    throw new AggregateError([error, ...failures], "NetWasm export session startup failed");
  }
}
