// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// The check may run the type's initializer, which may throw: that is at the line of the access it is made for.
internal sealed class InitializationCheckWriter : IInitializationCheckWriter
{
    public IReadOnlyList<CilInstruction> Write(CilInstruction access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return
        [
            new(-1, -1, CilOperation.LoadStaticFieldAddress, access.Operand) { SequencePointOffset = access.LineOffset },
            new(-1, -1, CilOperation.Pop, new CilOperand.None()),
        ];
    }
}
