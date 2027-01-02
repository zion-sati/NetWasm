// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import {
  describeFailureCause,
  executionFailure as ownExecutionFailure,
  executionResult as ownExecutionResult,
  failedExecutionResult as ownFailedExecutionResult,
  failureWithDetail,
  maxDetailLength,
  normalExecutionResult as ownNormalExecutionResult,
  normalizeDetail,
  withCleanupFailures,
} from "./own-execution-result.mjs";

export { describeFailureCause };

const completionKinds = new Set([
  "normal",
  "managedFailure",
  "managedCancellation",
  "callerCancellation",
  "contractFailure",
  "hostFailure",
]);
const failurePhases = new Set([
  "validation",
  "instantiation",
  "execution",
  "observation",
  "cleanup",
  "output",
]);
const cleanupPhases = new Set(["cleanup", "output"]);
const failureCodePattern = /^[a-z][a-z0-9.-]*$/;
const controlCharacterPattern = /\p{Cc}/u;
const minSignedInt32 = -0x80000000;
const maxSignedInt32 = 0x7fffffff;

export function normalExecutionResult(exitCode) {
  return checkedResult(ownNormalExecutionResult(exitCode));
}

export function failedExecutionResult(completionKind, phase, code, message, cause) {
  return checkedResult(ownFailedExecutionResult(completionKind, phase, code, message, cause));
}

export function executionFailure(phase, code, message, cause) {
  return checkedFailure(ownExecutionFailure(phase, code, message, cause));
}

export function isFailureDetail(value) {
  return typeof value === "string"
    && value.length !== 0
    && value.length <= maxDetailLength
    && value.trim() === value
    && !controlCharacterPattern.test(value);
}

// Hosts that must not disclose local paths rewrite each detail at their boundary.
export function mapFailureDetails(result, transform) {
  assertExecutionResult(result);
  if (typeof transform !== "function") {
    throw new TypeError("failure detail transform is required");
  }
  if (result.completionKind === "normal") return result;
  const map = item => "detail" in item
    ? checkedFailure(failureWithDetail(item.phase, item.code, item.message, normalizeDetail(textOf(transform(item.detail)))))
    : item;
  return checkedResult(ownExecutionResult(
    result.completionKind,
    null,
    map(result.primaryFailure),
    result.cleanupFailures.map(map)));
}

function textOf(value) {
  if (typeof value !== "string") {
    throw new TypeError("failure detail transform must return text");
  }
  return value;
}

export function appendCleanupFailures(outcome, cleanupFailures) {
  assertExecutionResult(outcome);
  if (!Array.isArray(cleanupFailures)) {
    throw new TypeError("cleanup failures must be an array");
  }
  for (const item of cleanupFailures) {
    assertFailure(item);
    if (!cleanupPhases.has(item.phase)) {
      throw new TypeError("cleanup failures require cleanup or output phase");
    }
  }
  return cleanupFailures.length === 0 ? outcome : checkedResult(withCleanupFailures(outcome, cleanupFailures));
}

export function assertExecutionResult(result) {
  if (result === null || typeof result !== "object") {
    throw new TypeError("execution result is required");
  }
  if (result.schemaVersion !== 1) {
    throw new TypeError("execution result schema is unsupported");
  }
  if (!completionKinds.has(result.completionKind)) {
    throw new TypeError("execution completion kind is unsupported");
  }
  if (!Array.isArray(result.cleanupFailures)) {
    throw new TypeError("execution cleanup failures must be an array");
  }
  for (const item of result.cleanupFailures) {
    assertFailure(item);
    if (!cleanupPhases.has(item.phase)) {
      throw new TypeError("execution cleanup failure phase is invalid");
    }
  }
  if (result.completionKind === "normal") {
    if (!Number.isInteger(result.exitCode)
        || result.exitCode < minSignedInt32
        || result.exitCode > maxSignedInt32
        || result.primaryFailure !== null
        || result.cleanupFailures.length !== 0) {
      throw new TypeError("normal execution result is invalid");
    }
    return;
  }
  if (result.exitCode !== null || result.primaryFailure === null) {
    throw new TypeError("failed execution result is invalid");
  }
  assertFailure(result.primaryFailure);
}

function checkedResult(result) {
  assertExecutionResult(result);
  return result;
}

function checkedFailure(failure) {
  assertFailure(failure);
  return failure;
}

function assertFailure(item) {
  if (item === null || typeof item !== "object" || !failurePhases.has(item.phase)) {
    throw new TypeError("execution failure is invalid");
  }
  if (typeof item.code !== "string" || !failureCodePattern.test(item.code)) {
    throw new TypeError("execution failure code is invalid");
  }
  if (typeof item.message !== "string"
      || item.message.length === 0
      || item.message.trim() !== item.message
      || controlCharacterPattern.test(item.message)) {
    throw new TypeError("execution failure message is invalid");
  }
  if ("detail" in item && !isFailureDetail(item.detail)) {
    throw new TypeError("execution failure detail is invalid");
  }
}
