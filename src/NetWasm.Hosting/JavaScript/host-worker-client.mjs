// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The createWorker() of a generated client module.

import { openWorkerSession } from "./host-worker-session.mjs";
import { readHandlerOptions } from "./page-open-options.mjs";
import { assertPlainDataObject } from "./plain-data-object.mjs";
import { consoleLine, readEnvironmentOverride } from "./session-options.mjs";

const optionNames = new Set(["environment", "onNotification", "stderr", "stdout"]);
const mountsNothing = { attach: async () => () => {} };

// `exports` has the number of parameters of each export, `files` are the build's, `fileMounts` those of a client whose
// program uses files, and `startWorker` starts the worker's script.
export function createWorkerFactory({ exports, fileMounts = mountsNothing, files, startWorker }) {
  const names = Object.keys(exports);
  return async function createWorker(options = {}) {
    readHandlerOptions(options, optionNames, "createWorker() options");
    const opening = { environment: readEnvironmentOverride(options.environment, "worker environment"), exports: names, files };
    const session = openWorkerSession(startWorker(), {
      onNotification: options.onNotification,
      opening,
      stderr: options.stderr ?? consoleLine("error"),
      stdout: options.stdout ?? consoleLine("log"),
    });
    await session.opened;
    // A mount the worker cannot take ends it.
    const detach = await fileMounts.attach(session).catch(cause => { session.terminate(); throw cause; });
    return Object.freeze({
      ...Object.fromEntries(names.map(name => [name, exported(session, name, exports[name])])),
      dispose() {
        detach();
        return session.dispose();
      },
      terminate() {
        detach();
        session.terminate();
      },
    });
  };
}

// An export takes its own parameters, and { signal } after them.
function exported(session, name, count) {
  return async (...given) => session.call(name, given.slice(0, count), readSignal(given[count]));
}

function readSignal(options) {
  if (options === undefined) return undefined;
  assertPlainDataObject(options, "worker call options");
  const { signal, ...others } = options;
  if (Object.keys(others).length !== 0 || signal !== undefined && !(signal instanceof AbortSignal)) {
    throw new TypeError("worker call options take a signal, an AbortSignal, and nothing else");
  }
  return signal;
}
