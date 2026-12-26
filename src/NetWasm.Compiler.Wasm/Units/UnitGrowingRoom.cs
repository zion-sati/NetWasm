// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;

namespace NetWasm.Compiler.Wasm.Units;

// One array holds the whole encoding, which callers read back while they write.
internal sealed class UnitGrowingRoom : IUnitWriterRoom
{
    internal static UnitGrowingRoom Instance { get; } = new();

    public void Make(ArrayBufferWriter<byte> written)
    {
    }
}
