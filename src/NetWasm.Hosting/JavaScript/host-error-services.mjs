// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What managed code asks of the JavaScript error an import failed with, and of a value it holds by handle.
export function createErrorServices(host) {
  const { errors, handles } = host;
  return {
    ...errors.services,
    // A failed import's error that is a managed exception coming back: its managed handle, or none. A program that gave
    // JavaScript no managed value has no such error.
    error_pending_managed: () => host.managedValues?.errorHandle(errors.pendingValue()) ?? 0n,
    value_copy: handle => handle === 0 ? 0 : handles.acquire(handles.get(handle)),
    value_release(handle) {
      if (handle !== 0) handles.release(handle);
    },
  };
}
