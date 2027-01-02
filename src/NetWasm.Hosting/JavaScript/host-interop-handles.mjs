// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createInteropHandleTable } from "./interop-handle-table.mjs";

// The JavaScript values a program holds by handle, made when it is first needed. Only the parts of the host that take or
// give a handle import this, so the page of a program without any does not carry the table.
export const interopHandles = host => host.handles ??= createInteropHandleTable();
