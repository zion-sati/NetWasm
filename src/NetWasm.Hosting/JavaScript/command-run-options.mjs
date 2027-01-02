// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { readEnvironmentOverride } from "./session-options.mjs";

const optionKeys = new Set(["arguments", "environment", "signal", "stderr", "stdout"]);

// The options a program passed to run(), checked.
export function readCommandRunOptions(options) {
  if (options === undefined) return {};
  if (options === null || typeof options !== "object" || Array.isArray(options)) {
    throw new TypeError("run options must be an object");
  }
  for (const key of Object.keys(options)) {
    if (!optionKeys.has(key)) throw new TypeError(`unknown run option ${key}`);
  }
  if (options.arguments !== undefined && (!Array.isArray(options.arguments)
      || options.arguments.some(argument => typeof argument !== "string"))) {
    throw new TypeError("run arguments must be an array of strings");
  }
  for (const key of ["stdout", "stderr"]) {
    if (options[key] !== undefined && typeof options[key] !== "function") {
      throw new TypeError(`run ${key} must be a line callback`);
    }
  }
  if (options.signal != null && !(options.signal instanceof AbortSignal)) {
    throw new TypeError("run signal must be an AbortSignal");
  }
  return {
    arguments: options.arguments === undefined ? undefined : Object.freeze([...options.arguments]),
    environment: readEnvironmentOverride(options.environment, "run environment"),
    signal: options.signal,
    stderr: options.stderr,
    stdout: options.stdout,
  };
}
