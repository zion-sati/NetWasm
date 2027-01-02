// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The app's own files: descriptors are objects of the app's, whose methods are those of wasi:filesystem/types. A method
// returns its value, or for an open and a status a promise of it, which the async methods of C#'s File wait for. One that
// fails throws an error whose payload is an error-code. The imports' functions are in host-wasi-file-paths.mjs and
// host-served-file-streams.mjs.

import { check, list } from "./host-served-checks.mjs";
import { fileOutcomes } from "./host-served-file-outcomes.mjs";
import { servedFailure, serveFunction } from "./host-served-functions.mjs";
import { ownDirectories } from "./host-served-own-files.mjs";
import { createServedStreams } from "./host-served-streams.mjs";
import { writeOutcome } from "./host-wasi-file-types.mjs";

const returned = 2;
const typesFunction = method => `wasi:filesystem/types ${method}`;
const disposeName = typesFunction("[Symbol.dispose]");
// An object may have either key, as not every engine has Symbol.dispose.
const dispose = value => (value?.[Symbol.dispose] ?? value?.[Symbol.for("dispose")])?.call(value);

const checkDescriptor = value => check(value instanceof Object, value, "a descriptor");

// The descriptors the program holds, by number. Each is disposed when the program lets go of it, or with the session.
function createDescriptors(host) {
  const held = new Map();
  let next = 1;
  host.closing.push(() => [...held.values()].reverse().forEach(descriptor => {
    try { dispose(descriptor); } catch (cause) { host.fail(servedFailure(disposeName, cause)); }
  }));
  return {
    acquire(descriptor) {
      held.set(next, checkDescriptor(descriptor));
      return next++;
    },
    get(handle) {
      const descriptor = held.get(handle);
      if (descriptor === undefined) throw new WebAssembly.RuntimeError(`invalid descriptor ${handle}`);
      return descriptor;
    },
    release(handle) {
      const descriptor = this.get(handle);
      held.delete(handle);
      serveFunction(host, disposeName, dispose)(descriptor);
    },
  };
}

// `getDirectories` is the app's, and `ownFiles` are the program's, by name.
export function createServedFiles(host, canonical, { waitables, subtasks }, getDirectories, ownFiles) {
  const handles = createDescriptors(host);
  // Calls the app, which may not call the program meanwhile.
  const serve = (method, call) => serveFunction(host, typesFunction(method), call)();

  // Waits for a promise of the app's. A program that stops waiting has no use for a descriptor that comes later.
  const wait = (method, answer, settle) => subtasks.start(complete => {
    let stopped = false;
    answer.then(val => ({ tag: "ok", val }), fileOutcomes.thrown).then(outcome => {
      if (stopped) dispose(outcome.val);
      else complete(() => settle(outcome));
    }).catch(cause => host.fail(servedFailure(typesFunction(method), cause)));
    return () => { stopped = true; };
  });

  return Object.freeze({
    canonical,
    handles,
    serve,
    waitables,
    streams: createServedStreams(host, canonical, waitables),
    getDirectories: () => serveFunction(host, "wasi:filesystem/preopens getDirectories",
      () => [...ownDirectories(ownFiles), ...list(getDirectories()).map(([descriptor, path]) => [checkDescriptor(descriptor), path])])(),
    run: (result, descriptor, method, given, offset, writeValue) => serve(method, () => {
      const settle = outcome => writeOutcome(canonical, canonical.toNumber(result), outcome, offset, writeValue);
      let answer;
      try {
        answer = handles.get(descriptor)[method](...given);
      } catch (cause) {
        settle(fileOutcomes.thrown(cause));
        return returned;
      }
      if (typeof answer?.then === "function") return wait(method, answer, settle);
      settle({ tag: "ok", val: answer });
      return returned;
    }),
    // Calls a method that gives the outcome apart from its answer, as it may come later. `failed` makes the answer of one
    // that threw.
    ask(descriptor, method, given, failed) {
      try {
        return descriptor[method](...given);
      } catch (cause) {
        return failed(fileOutcomes.thrown(cause));
      }
    },
  });
}
