// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitByteSource
{
    // What is left to read, extended to at least the count of bytes where there are that many.
    ReadOnlyMemory<byte> Extend(ReadOnlyMemory<byte> left, int count);
}
