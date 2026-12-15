// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The error an engine throws when its call stack runs out: V8's and JavaScriptCore's RangeError "Maximum call stack
// size exceeded", SpiderMonkey's InternalError "too much recursion". A wrapper's cause counts. Every host loads this,
// to name the failure, so the engine-stack probe stays in its own module.
export function isStackExhaustion(error) {
  for (let depth = 0; depth < 8 && error !== null && typeof error === "object"; depth++) {
    let name;
    let message;
    try {
      ({ name, message } = error);
    } catch {
      // An error whose name or message can't be read is not the engine's; its cause may be.
    }
    if (typeof message === "string" && (name === "RangeError"
      ? message.startsWith("Maximum call stack size exceeded")
      : name === "InternalError" && message === "too much recursion")) {
      return true;
    }
    try {
      error = Object.hasOwn(error, "cause") ? error.cause : null;
    } catch {
      // A cause that can't be read, as a proxy's or a throwing getter's, names nothing.
      return false;
    }
  }
  return false;
}
