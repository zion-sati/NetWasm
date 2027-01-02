// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

// The reader has every byte from the start.
internal sealed class UnitWholeByteSource : IUnitByteSource
{
    internal static UnitWholeByteSource Instance { get; } = new();

    public ReadOnlyMemory<byte> Extend(ReadOnlyMemory<byte> left, int count) => left;
}
