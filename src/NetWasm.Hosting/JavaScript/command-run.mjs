// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import {
  consoleLine,
  createLineOutput,
  mergeEnvironment,
} from "./session-options.mjs";
import { readCommandRunOptions } from "./command-run-options.mjs";

// The generated run() helper: one published command deployment, its build's
// arguments, environment and grants, and per-call overrides. Arguments replace
// everything after the program name, as Main sees them; environment values
// merge over the build's; output arrives as lines.
export function createCommandRun(executeNetWasm) {
  if (typeof executeNetWasm !== "function") {
    throw new TypeError("command run requires executeNetWasm");
  }
  return async function runNetWasm({ configuration, options, startup }) {
    const selected = readCommandRunOptions(options);
    const merged = mergeEnvironment(configuration, selected.environment);
    const stdout = createLineOutput(selected.stdout ?? consoleLine("log"));
    const stderr = createLineOutput(selected.stderr ?? consoleLine("error"));
    try {
      return await executeNetWasm({
        request: {
          schemaVersion: 1,
          buildFingerprint: startup.buildFingerprint,
          deploymentManifestSha256: startup.manifestSha256,
          arguments: selected.arguments === undefined
            ? merged.arguments
            : [...merged.arguments.slice(0, 1), ...selected.arguments],
          environment: merged.environment,
          grants: merged.grants,
          applicationImports: merged.applicationImports,
        },
        stdout: stdout.sink,
        stderr: stderr.sink,
        // A run in a page or worker has no standard input.
        stdin: null,
        signal: selected.signal ?? null,
      });
    } finally {
      stdout.flush();
      stderr.flush();
    }
  };
}
