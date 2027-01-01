// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host in a Web Worker: opens the app for its page, and runs the calls the page sends. Calls run
// concurrently, as they do on a page: each starts when it arrives, and an asynchronous one's awaits let the next one run.
//
// The page sends { kind: "open", environment, exports, files }, then any number of { kind: "call", id, name, parameters }
// and { kind: "files", id, name, parameters }, and { kind: "close" } last. The worker answers with { kind: "ready" },
// { kind: "result", id, value } or { kind: "error", id, error } for each call, and { kind: "closed" }. Between them it sends
// { kind: "line", stream, text }, and host-worker-notifier.mjs { kind: "notification", operation, arguments }. An error without an id ended the app.

import { describeWorkerError } from "./host-worker-error-description.mjs";

// `files` has the mount, unmount, sync and close of a program that uses files, `openPage` opens the app, and `post` sends the
// page a message, with what to move instead of copying.
export function createHostWorker({ files, openPage, post }) {
  let app;
  let running = 0;
  let closing = false;

  const fail = (cause, operation, category) => post({ kind: "error", id: null, error: describeWorkerError(cause, operation, category) });
  const line = stream => text => post({ kind: "line", stream, text });

  async function answer({ id, name, parameters }, functions) {
    running++;
    try {
      const value = await functions[name](...parameters);
      post({ kind: "result", id, value }, ownBuffers(value));
    } catch (cause) {
      post({ kind: "error", id, error: describeWorkerError(cause, name) });
    } finally {
      running--;
      await closeOnceIdle();
    }
  }

  // The page's calls all get their answers first.
  async function closeOnceIdle() {
    if (!closing || running !== 0) return;
    try {
      try {
        await app.close();
      } finally {
        // The worker's end would unlock them too, but the browser may take a moment for that, and the page's next worker
        // opens them at once.
        files?.close();
      }
      post({ kind: "closed" });
    } catch (cause) {
      fail(cause, "close");
    }
  }

  const receivers = {
    async open({ environment, exports, files: published }) {
      try {
        app = await openPage({
          exports,
          files: published,
          options: {
            environment,
            stderr: line("stderr"),
            stdout: line("stdout"),
          },
        });
      } catch (cause) {
        fail(cause, "startup", "startupFailure");
        return;
      }
      app.failure.then(cause => { if (cause !== null) fail(cause, "session"); });
      post({ kind: "ready" });
    },
    call: message => answer(message, app),
    files: message => answer(message, files),
    close() {
      closing = true;
      return closeOnceIdle();
    },
  };

  return Object.freeze({
    fail,
    receive: message => receivers[message.kind](message),
  });
}

// An array a call returns is the worker's own copy, so it moves to the page instead of being copied again.
function ownBuffers(value) {
  return ArrayBuffer.isView(value) && value.buffer instanceof ArrayBuffer && value.byteLength === value.buffer.byteLength
    ? [value.buffer]
    : [];
}
