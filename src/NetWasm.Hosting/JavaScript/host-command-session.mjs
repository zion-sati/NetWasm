// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// One run of a command program in a generated host: starts it, runs its event loop until Main has finished, and closes it.

import { executeCommand } from "./command-executor.mjs";
import { createEventLoop } from "./host-event-loop.mjs";
import { createHostInstance } from "./host-instance.mjs";
import { createHostTurn } from "./host-turn.mjs";
import { NetWasmExitError, NetWasmHostError } from "./managed-errors.mjs";
import { executionFailure, failedExecutionResult, withCleanupFailures } from "./own-execution-result.mjs";
import { createTerminalManagedExport } from "./terminal-managed-export.mjs";
import { reportUnexpectedFailure } from "./unexpected-failure.mjs";

// `program` is the generated module's and `module` the compiled WebAssembly module. `options` are createHostInstance's,
// without the lifetime, which is this run's. The result is an execution result, whatever happens to the program.
export async function runHostCommand(program, module, { instantiate, signal, ...options }) {
  const main = createMainRun();
  let instance;
  // What cannot be closed is added to the outcome, which stays the run's.
  const close = async outcome => {
    try {
      await instance?.drainTerminalReports();
      instance?.close(main.cause());
      return outcome;
    } catch (cause) {
      reportUnexpectedFailure("host.interop-close", cause);
      return withCleanupFailures(outcome, [executionFailure("cleanup", "host.interop-close",
        "The execution host could not close managed interop.", cause)]);
    }
  };
  let functions;
  try {
    instance = createHostInstance(program, { ...options, lifetime: main.lifetime });
    const running = await instantiate(module, instance.imports);
    instance.bindInstance(running);
    functions = running.exports;
  } catch (cause) {
    main.lifetime.observeAsyncFailure(cause);
    reportUnexpectedFailure("host.raw-instantiate", cause);
    return close(failedExecutionResult("hostFailure", "instantiation", "host.raw-instantiate",
      "The execution host could not instantiate the raw module.", cause));
  }
  const start = createTerminalManagedExport("run", () => main.start(functions, program.startArgument, instance.waits),
    instance.consumeTerminalEvent, () => functions.exception_clear_active());
  return close(await executeCommand({ run: () => start().catch(readExitCode), signal }));
}

// Environment.Exit is a normal end.
function readExitCode(cause) {
  if (cause instanceof NetWasmExitError) return cause.exitCode;
  throw cause;
}

// Main, from its start to its exit code, and what the instance may do in between.
function createMainRun() {
  let loop;
  let ended = false;
  let failure;
  let settle;
  const exitCode = new Promise((resolve, reject) => { settle = { resolve, reject }; });
  // A program that cannot start fails before anything waits for the exit code.
  exitCode.catch(() => {});

  const end = () => {
    ended = true;
    loop?.stop();
  };
  const finish = code => {
    if (ended) return;
    end();
    // A Main that returns nothing succeeded.
    settle.resolve(code ?? 0);
  };
  const fail = cause => {
    if (ended) return;
    end();
    failure = cause;
    settle.reject(cause);
  };
  const assertRunning = () => {
    if (ended) throw new NetWasmHostError("The program has ended");
  };

  return {
    cause: () => failure,
    lifetime: {
      assertAvailable: assertRunning,
      assertAsyncDeliveryAvailable: assertRunning,
      observeAsyncCompletion(error) {
        if (error === undefined) loop?.turn();
        else fail(error);
      },
      observeAsyncFailure: fail,
      turn: () => loop?.turn(),
    },
    start(functions, argument, waits) {
      const resume = functions["netwasm.entry.callback"];
      if (resume === undefined) {
        // A function that JavaScript called may have caught the program's exit, which stays its end.
        try { finish(functions.run(argument)); } catch (cause) { fail(cause); }
      } else {
        // An asynchronous Main returns to its host whenever it waits. Its loop ends once Main has.
        const step = enter => (...event) => {
          const code = enter(...event);
          if ((code & 0xf) === 0) finish(functions["netwasm.entry.exit_code"]());
          return code;
        };
        let enter = () => {
          enter = () => resume(0, 0, 0);
          return functions.run(argument);
        };
        loop = createEventLoop({
          run: step(() => enter()), resume: step(resume), createTurn: createHostTurn, waits, onFailure: fail,
        });
        loop.turn();
      }
      return exitCode;
    },
  };
}
