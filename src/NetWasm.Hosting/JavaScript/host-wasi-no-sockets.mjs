// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:sockets for a generated host, which has no network but HTTP: a program that can reach a socket still runs, and
// only the call that creates one or looks up a name fails.

import { NetWasmHostError } from "./managed-errors.mjs";

const failed = 1;
// The status of an asynchronous call that is done.
const returned = 2;
// wasi:sockets/types' error-code and ip-name-lookup's.
const notSupported = 1;
const permanentResolverFailure = 4;

// Both errors hold a pointer in another case, so they start at the next one.
function fail(canonical, result, error) {
  const address = canonical.toNumber(result);
  const view = canonical.view();
  view.setUint8(address, failed);
  view.setUint8(address + canonical.pointerSize, error);
}

export const refuseSocket = canonical => (family, result) => fail(canonical, result, notSupported);

export const refuseLookup = canonical => (name, length, result) => {
  fail(canonical, result, permanentResolverFailure);
  return returned;
};

export function unexpectedSocket() {
  throw new NetWasmHostError("The program uses a socket or a TLS connection that this host never gave it");
}
