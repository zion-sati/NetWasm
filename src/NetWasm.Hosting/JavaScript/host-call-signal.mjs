// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An asynchronous export takes a trailing { signal }, as a worker call does. The caller stops waiting when it aborts;
// the managed call runs on, and asking it to stop is an ordinary call to another export.

// Takes the options that follow an export's arguments, if there are any, and returns their signal or null.
export function takeSignal(given, count) {
  if (given.length !== count + 1) return null;
  const options = given.pop();
  if (options === null || typeof options !== "object" || Reflect.ownKeys(options).some(key => key !== "signal")) {
    throw new TypeError("managed export call options are invalid");
  }
  const signal = options.signal ?? null;
  if (signal !== null && !(signal instanceof AbortSignal)) {
    throw new TypeError("managed export call signal must be an AbortSignal");
  }
  return signal;
}

export function abandonOnAbort(signal, completion) {
  if (signal === null) return completion;
  return new Promise((resolve, reject) => {
    const abort = () => reject(signal.reason);
    signal.addEventListener("abort", abort, { once: true });
    completion.then(resolve, reject).finally(() => signal.removeEventListener("abort", abort));
  });
}
