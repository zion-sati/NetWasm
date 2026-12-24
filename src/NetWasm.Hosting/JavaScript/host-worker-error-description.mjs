// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An error on its way from a worker to its page. A message can carry data and not an error's class, so the worker
// describes the error and the page makes a NetWasmWorkerError of it.

import { describeFailureCause } from "./execution-result.mjs";
import { NetWasmManagedError } from "./managed-errors.mjs";

const categories = [
  // A task the program canceled rejects with an AbortError, on the page as here.
  ["cancelled", error => error.name === "AbortError"],
  ["guestFailure", error => error instanceof NetWasmManagedError],
  ["trap", error => error instanceof WebAssembly.RuntimeError],
];

// `operation` is what the page asked for, and `category` what to call an error that none of the kinds above fits.
export function describeWorkerError(cause, operation, category = "hostFailure") {
  const error = cause instanceof Error ? cause : new Error(String(cause));
  const causes = causeChain(error);
  return {
    category: categories.find(([, matches]) => matches(error))?.[0] ?? category,
    detail: describeFailureCause(causes.at(-1)) ?? null,
    exitCode: causes.find(item => item.exitCode !== undefined)?.exitCode ?? null,
    managed: error.managed ?? null,
    message: error.message,
    operation,
    remoteStack: causes.map(item => item.stack).filter(Boolean).join("\ncaused by ") || null,
  };
}

// The error and what caused it, outermost first.
function causeChain(error) {
  const chain = [];
  for (let item = error; item instanceof Error && !chain.includes(item); item = item.cause) chain.push(item);
  return chain;
}
