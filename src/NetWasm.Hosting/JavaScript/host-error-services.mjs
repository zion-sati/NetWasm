// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { interopHandles } from "./host-interop-handles.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";

// A program with imports starts with this: each import's line gives the channel what its function throws.
export function openErrorChannel(host) {
  host.errors = createJavaScriptErrorChannel(interopHandles(host));
}

// A failed import's error that is a managed exception coming back: its managed handle, or none. A program that gave
// JavaScript no managed value has no such error.
export const pendingManagedError = host => () => host.managedValues?.errorHandle(host.errors.pendingValue()) ?? 0n;
