// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Mirrors NetWasmRuntimeFeatureIds in NetWasm.Compiler.Core: every runtime feature the
// compiler may record, in ordinal order. runtime-feature-ids.test.mjs fails on drift.
export const runtimeFeatureIds = Object.freeze([
  "array-set-value",
  "dispatch-miss-report",
  "ephemeron-handles",
  "finalization",
  "local-time",
  "object-clone",
  "object-generation",
  "random-seed",
  "reference-write-barrier",
  "shared-arrays",
  "stack-trace",
  "stack-trace-renaming",
  "startup-snapshot",
  "strong-handles",
  "structured-command-diagnostics",
  "type-extension",
  "unhandled-exception-report",
  "uninitialized-arrays",
  "unobserved-task-report",
  "value-frames",
  "weak-handles",
  "young-collection",
]);
