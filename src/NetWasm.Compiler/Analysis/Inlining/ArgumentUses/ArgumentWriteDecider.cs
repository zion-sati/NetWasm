// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal sealed class ArgumentWriteDecider : IArgumentWriteDecider
{
    public bool IsWritten(CilMethodBody body, int argument)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions.Any(instruction => instruction is
        { Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index index } &&
            index.Value == argument);
    }
}
