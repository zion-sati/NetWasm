// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class StaticDataRoomReader : IStaticDataRoomReader
{
    public int? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction is
        {
            Operation: CilOperation.LoadStaticFieldAddress,
            Operand: CilOperand.FieldInstance { Value.Definition.InitialData: { IsDefaultOrEmpty: false } data },
        } ? data.Length : null;
    }
}
