// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramWriterFactory(IUnitPlanSizePolicy sizes) : IKeptProgramWriterFactory
{
    private readonly IUnitPlanSizePolicy _sizes = sizes ?? throw new ArgumentNullException(nameof(sizes));

    public IKeptProgramPieces Create()
    {
        var room = new UnitPlanRoom(_sizes);
        return new KeptProgramPieces(new(new UnitNumberedStringWriter(), room, UnitPlanRoom.PieceLength), room);
    }
}
