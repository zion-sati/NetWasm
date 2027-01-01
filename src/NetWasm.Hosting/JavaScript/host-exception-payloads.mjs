// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How the managed exception of an async export reaches its promise: the program gives its details while it still has the
// exception, and the promise rejects with them once the type's name is known.

import { interopHandles } from "./host-interop-handles.mjs";
import { createManagedExceptionCapture } from "./managed-exception-capture.mjs";
import { createManagedExceptionPayloadConsumer } from "./managed-exception-payload-consumer.mjs";
import { createManagedExceptionTypeResolver } from "./managed-exception-type-resolver.mjs";

// The function the program imports.
export const captureManagedException = host => createManagedExceptionCapture({
  getMemory: () => host.memory,
  stringDataOffset: host.stringDataOffset,
  acquireHandle: interopHandles(host).acquire,
  stackTraceSymbols: host.stackTraceSymbols,
});

// The instance's, made when it is first needed.
export const exceptionReader = host => host.readException ??= createManagedExceptionPayloadConsumer({
  getHandle: interopHandles(host).get,
  releaseHandle: interopHandles(host).release,
  resolveType: createManagedExceptionTypeResolver({ loadArtifacts: host.loadArtifacts }),
});
