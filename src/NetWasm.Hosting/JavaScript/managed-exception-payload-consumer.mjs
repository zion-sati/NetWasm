// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { copyManagedExceptionDetails } from "./managed-exception-details.mjs";
import { normalizeInteropHandle } from "./interop-handle-table.mjs";

export function createManagedExceptionPayloadConsumer({ getHandle, releaseHandle, resolveType }) {
  return Object.freeze(async function consume(handle) {
    const normalized = normalizeInteropHandle(handle);
    if (normalized === 0) return null;
    let details;
    try {
      details = copyManagedExceptionDetails(getHandle(normalized));
    } finally {
      // Release synchronously, before asynchronous symbol resolution. Every
      // invocation retains its own copied details across concurrent lookups.
      releaseHandle(normalized);
    }
    const typeName = await resolveType(details.typeId);
    return copyManagedExceptionDetails({ ...details, typeName });
  });
}
