// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { _setStdout, stdout } from "@bytecodealliance/preview3-shim/cli";

// What C# wrote, for the cases.
const decoder = new TextDecoder();
globalThis.shimOutput = "";
_setStdout({ write(bytes) { globalThis.shimOutput += decoder.decode(bytes, { stream: true }); }, blockingFlush() {} });

export const { writeViaStream } = stdout;
