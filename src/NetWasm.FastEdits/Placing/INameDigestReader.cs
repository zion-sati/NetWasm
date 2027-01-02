// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Placing;

internal interface INameDigestReader
{
    // The SHA-256 of an edit's names. Null for names that the program does not have, or that nwc left as they are.
    (string? Types, string? Methods) Read(string module, string? types, string? methods);
}
