// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal sealed class InitializationCheckWriter : IInitializationCheckWriter
{
    public IReadOnlyList<CilInstruction> Write(CilInstruction access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return
        [
            new(-1, -1, CilOperation.LoadStaticFieldAddress, access.Operand),
            new(-1, -1, CilOperation.Pop, new CilOperand.None()),
        ];
    }
}
