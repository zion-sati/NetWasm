// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { unwrapContractError } from "./contract-error.mjs";

// The execution results a host writes from its own codes and messages, which it does not check: its tests do.
// execution-result.mjs checks the results that come from somewhere else.

export const maxDetailLength = 1024;

const controlCharacterRuns = /\p{Cc}+/gu;
const whitespaceRuns = /\s+/gu;

export function normalExecutionResult(exitCode) {
  return executionResult("normal", exitCode, null, []);
}

export function failedExecutionResult(completionKind, phase, code, message, cause) {
  return executionResult(completionKind, null, executionFailure(phase, code, message, cause), []);
}

// A cause is the value a host caught. It contributes a single-line `detail`;
// the stable code and message stay fixed for programmatic handling.
export function executionFailure(phase, code, message, cause) {
  return failureWithDetail(phase, code, message, cause === undefined ? undefined : describeFailureCause(cause));
}

export function failureWithDetail(phase, code, message, detail) {
  return Object.freeze(detail === undefined ? { phase, code, message } : { phase, code, message, detail });
}

export function describeFailureCause(cause) {
  return normalizeDetail(causeText(unwrapContractError(cause)));
}

// The outcome of a run whose cleanup failed: the first cleanup failure is the run's own when it had none.
export function withCleanupFailures(outcome, cleanupFailures) {
  if (cleanupFailures.length === 0) return outcome;
  return outcome.completionKind === "normal"
    ? executionResult("hostFailure", null, cleanupFailures[0], cleanupFailures.slice(1))
    : executionResult(outcome.completionKind, null, outcome.primaryFailure, [...outcome.cleanupFailures, ...cleanupFailures]);
}

export function executionResult(completionKind, exitCode, primaryFailure, cleanupFailures) {
  return Object.freeze({
    schemaVersion: 1,
    completionKind,
    exitCode,
    primaryFailure,
    cleanupFailures: Object.freeze([...cleanupFailures]),
  });
}

export function normalizeDetail(text) {
  const line = text.replace(controlCharacterRuns, " ").replace(whitespaceRuns, " ").trim();
  if (line.length === 0) return undefined;
  return line.length <= maxDetailLength
    ? line
    : `${line.slice(0, maxDetailLength - 1).trimEnd()}\u2026`;
}

function causeText(cause) {
  try {
    if (cause !== null && typeof cause === "object" && typeof cause.message === "string") {
      const name = typeof cause.name === "string" && cause.name.length !== 0 ? cause.name : "Error";
      return cause.message.length === 0 ? name : `${name}: ${cause.message}`;
    }
    return String(cause);
  } catch {
    return "";
  }
}
