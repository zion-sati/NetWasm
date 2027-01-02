// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitWriterRoom
{
    // Called before a value the written bytes leave no room for: takes them, or leaves them to grow.
    void Make(ArrayBufferWriter<byte> written);
}
