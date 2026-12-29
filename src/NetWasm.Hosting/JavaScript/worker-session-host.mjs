// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { describeFailureCause } from "./execution-result.mjs";
import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { NetWasmExitError } from "./managed-errors.mjs";
import { createSessionCollection } from "./session-collection.mjs";
import { readEnvironmentOverride } from "./session-options.mjs";
import { createWorkerSessionDispatcher } from "./worker-session-dispatcher.mjs";

const optionKeys = ["files", "openSession", "post", "scope", "terminate"];
const protocolVersion = 2;
const filePrefix = "netwasm:files:";

// files: the worker's in-memory file system (#142), whose mount, unmount and sync the page
// reaches through reserved operations, or null for a worker without file APIs.
// scope: the worker's global scope, whose timers and clock give the module's collector the worker's idle time
// and the quiet after the page's last operation.
export function createWorkerSessionHost(options) {
  assertExactDataObject(options, optionKeys, "worker session host options");
  if (typeof options.openSession !== "function" || typeof options.post !== "function"
      || typeof options.terminate !== "function") {
    throw new TypeError("worker session host actions are required");
  }
  if (options.files !== null && ["mount", "unmount", "sync"].some(name => typeof options.files?.[name] !== "function")) {
    throw new TypeError("worker session host files must be file mounts or null");
  }
  if (options.scope === null || typeof options.scope !== "object") {
    throw new TypeError("worker session host scope is invalid");
  }
  const fileOperations = options.files === null ? {} : {
    [`${filePrefix}mount`]: options.files.mount,
    [`${filePrefix}unmount`]: options.files.unmount,
    [`${filePrefix}sync`]: options.files.sync,
  };
  const requestIdle = selectIdleScheduler(options.scope);
  const quietTimer = selectQuietTimer(options.scope);
  let state = "waiting";
  let generation = null;
  let dispatcher = null;

  return Object.freeze({
    async receive(message) {
      if (state === "terminated") return;
      if (state === "waiting") {
        const initialize = validateInitialize(message);
        generation = initialize.generation;
        state = "starting";
        try {
          const session = readSession(await options.openSession(Object.freeze({
            environment: initialize.environment,
            generation,
            notify,
            startup: initialize.startup,
            stderr: outputSink("stderr"),
            stdout: outputSink("stdout"),
          })));
          if (state === "terminated") {
            await session.close();
            return;
          }
          // Opening ran the module, and so does each operation the page sends it; a file operation does not.
          const moduleRan = createSessionCollection({
            collectWhenIdle: session.collectWhenIdle,
            collectWhenQuiet: session.collectWhenQuiet,
            quietTimer,
            requestIdle,
          });
          moduleRan();
          dispatcher = createWorkerSessionDispatcher({
            close: session.close,
            exports: { ...reportingRuns(session.exports, moduleRan), ...fileOperations },
            generation,
            onFailure: cause => {
              terminate(postTerminalFailure(cause, "delivery"));
            },
            post: (message, transfer) => {
              options.post(message, transfer);
              if (message.kind === "closed") state = "terminated";
            },
          });
          state = "ready";
          options.post(Object.freeze({
            protocolVersion,
            generation,
            kind: "ready",
            operations: dispatcher.operations.filter(operation => !operation.startsWith(filePrefix)),
          }));
          session.failure.then(cause => {
            if (cause !== null && state !== "terminated") {
              terminate(postTerminalFailure(cause, "session"));
            }
          }, cause => {
            if (state !== "terminated") {
              terminate(postTerminalFailure(cause, "session"));
            }
          });
        } catch (cause) {
          terminate(postTerminalFailure(cause, "startup"));
        }
        return;
      }
      if (state !== "ready") {
        const cause = new Error("worker is not ready");
        terminate(postTerminalFailure(cause, "startup"));
        return;
      }
      try {
        await dispatcher.receive(message);
      } catch (cause) {
        terminate(postTerminalFailure(cause, "protocol"));
      }
    },
    terminate,
  });

  function notify(operation, arguments_ = []) {
    if (state === "terminated") return;
    if (typeof operation !== "string" || operation.length === 0 || !Array.isArray(arguments_)) {
      throw new TypeError("worker notification requires a name and argument array");
    }
    options.post(Object.freeze({
      protocolVersion, generation, kind: "notification", operation, arguments: arguments_,
    }));
  }

  // Guest output is forwarded to the page, where the client delivers it as lines.
  function outputSink(stream) {
    return Object.freeze({
      write(bytes) {
        if (state === "terminated") return;
        options.post(Object.freeze({
          protocolVersion, generation, kind: "output", stream, bytes: new Uint8Array(bytes),
        }));
      },
    });
  }

  function terminate(undeliveredCause = null) {
    if (state === "terminated") return;
    state = "terminated";
    try { options.terminate(undeliveredCause); } catch {}
  }

  function postTerminalFailure(cause, operation) {
    const error = cause instanceof Error ? cause : new Error("worker failed");
    try {
      options.post(Object.freeze({
        protocolVersion,
        generation,
        kind: "failure",
        requestId: null,
        error: Object.freeze({
          category: operation === "startup" ? "startupFailure" : "hostFailure",
          detail: describeFailureCause(cause) ?? null,
          message: error.message || "worker failed",
          operation,
          stack: typeof error.stack === "string" ? error.stack : null,
          ...(error instanceof NetWasmExitError ? { exitCode: error.exitCode } : {}),
        }),
      }));
      return null;
    } catch {
      return error;
    }
  }
}

function validateInitialize(value) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError("worker initialization is invalid");
  }
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const keys = Object.keys(descriptors).sort();
  const expected = ["environment", "generation", "kind", "protocolVersion", "startup"];
  if (keys.length !== expected.length || keys.some((key, index) => key !== expected[index])
      || Object.values(descriptors).some(descriptor => !descriptor.enumerable || !("value" in descriptor))
      || value.protocolVersion !== protocolVersion || value.kind !== "initialize") {
    throw new TypeError("worker initialization contract is invalid");
  }
  validateGeneration(value.generation);
  const startup = snapshotStartup(value.startup);
  const environment = readEnvironmentOverride(value.environment, "worker environment");
  return Object.freeze({ environment, generation: value.generation, startup });
}

function snapshotStartup(value) {
  assertExactDataObject(value, ["buildFingerprint", "manifestSha256"], "worker startup");
  validateDigest(value.buildFingerprint, "worker build fingerprint");
  validateDigest(value.manifestSha256, "worker manifest digest");
  return Object.freeze({
    buildFingerprint: value.buildFingerprint,
    manifestSha256: value.manifestSha256,
  });
}

function readSession(value) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || value.exports === null || typeof value.exports !== "object"
      || typeof value.close !== "function" || !(value.failure instanceof Promise)) {
    throw new TypeError("worker session opener returned an invalid session");
  }
  return Object.freeze({
    close: value.close.bind(value),
    collectWhenIdle: value.collectWhenIdle,
    collectWhenQuiet: value.collectWhenQuiet,
    exports: value.exports,
    failure: value.failure,
  });
}

// The session's exports, each function reporting that the module ran before it runs.
function reportingRuns(exports, moduleRan) {
  return Object.fromEntries(Object.entries(exports).map(([name, member]) => [name,
    typeof member !== "function" ? member : function (...parameters) {
      moduleRan();
      return member.apply(this, parameters);
    }]));
}

function validateGeneration(value) {
  if (typeof value !== "string" || value.length === 0 || value.length > 128
      || /[\u0000-\u001f\u007f]/u.test(value)) {
    throw new TypeError("worker generation is invalid");
  }
}

function validateDigest(value, label) {
  if (typeof value !== "string" || !/^[0-9a-f]{64}$/u.test(value)) {
    throw new TypeError(`${label} is invalid`);
  }
}

function assertExactDataObject(value, keys, label) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError(`${label} is invalid`);
  }
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const actual = Object.keys(descriptors).sort();
  if (actual.length !== keys.length || actual.some((key, index) => key !== keys[index])
      || Object.values(descriptors).some(descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError(`${label} shape is invalid`);
  }
}
