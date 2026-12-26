// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A page's end of one worker. The messages are those of host-worker.mjs.

import { NetWasmWorkerError, readWorkerError } from "./host-worker-error.mjs";

// `opening` is what the worker opens its app with, and the functions get the program's notifications and its lines.
export function openWorkerSession(worker, { onNotification, opening, stderr, stdout }) {
  const output = { stderr, stdout };
  // The calls without an answer yet, by id.
  const waiting = new Map();
  let nextId = 1;
  // Why a later call is refused, and what ended the worker.
  let refusal = null;
  let ending = null;
  let disposal = null;
  const opened = Promise.withResolvers();

  function end(error) {
    if (ending !== null) return;
    ending = { error };
    refusal ??= error;
    worker.terminate();
    opened.reject(error);
    for (const { reject } of waiting.values()) reject(error);
    waiting.clear();
    disposal?.reject(error);
  }

  function settle(id, read) {
    const call = waiting.get(id);
    waiting.delete(id);
    // Without one, the caller gave up on it.
    if (call !== undefined) read(call);
  }

  const receivers = {
    ready: () => opened.resolve(),
    result: ({ id, value }) => settle(id, call => call.resolve(value)),
    error({ id, error }) {
      if (id === null) end(readWorkerError(error));
      else settle(id, call => call.reject(readWorkerError(error)));
    },
    line: ({ stream, text }) => output[stream](text),
    notification: ({ operation, arguments: values }) => onNotification?.(Object.freeze({ operation, arguments: Object.freeze(values) })),
    closed() {
      ending = { error: null };
      worker.terminate();
      disposal.resolve();
    },
  };
  // A terminated worker's last messages may still arrive.
  worker.addEventListener("message", ({ data }) => { if (ending === null) receivers[data.kind](data); });
  worker.addEventListener("messageerror", () => end(new NetWasmWorkerError("The page could not read a message of its worker")));
  worker.addEventListener("error", ({ message }) => end(new NetWasmWorkerError(message || "The worker could not be started")));
  worker.postMessage({ kind: "open", ...opening });

  // Sends the worker a call. `signal` ends the wait for its answer, not the call.
  function request(kind, name, parameters, signal) {
    return new Promise((resolve, reject) => {
      if (refusal !== null) throw refusal;
      signal?.throwIfAborted();
      const id = nextId++;
      worker.postMessage({ kind, id, name, parameters });
      const abandon = () => settle(id, () => reject(signal.reason));
      const answered = finish => value => {
        signal?.removeEventListener("abort", abandon);
        finish(value);
      };
      waiting.set(id, { resolve: answered(resolve), reject: answered(reject) });
      signal?.addEventListener("abort", abandon, { once: true });
    });
  }

  return Object.freeze({
    opened: opened.promise,
    call: (name, parameters, signal) => request("call", name, parameters, signal),
    files: (name, ...parameters) => request("files", name, parameters),
    // The calls made so far still get their answers.
    dispose() {
      if (disposal === null) {
        disposal = Promise.withResolvers();
        refusal ??= new NetWasmWorkerError("The worker was disposed");
        if (ending === null) worker.postMessage({ kind: "close" });
        else if (ending.error === null) disposal.resolve();
        else disposal.reject(ending.error);
      }
      return disposal.promise;
    },
    terminate() {
      if (ending !== null) return;
      end(new NetWasmWorkerError("The worker was terminated"));
      ending = { error: null };
    },
  });
}
