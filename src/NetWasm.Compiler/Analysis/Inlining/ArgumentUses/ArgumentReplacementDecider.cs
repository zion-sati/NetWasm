// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal sealed class ArgumentReplacementDecider(IFieldAddressReadDecider fieldReads) : IArgumentReplacementDecider
{
    private readonly IFieldAddressReadDecider _fieldReads = fieldReads ?? throw new ArgumentNullException(nameof(fieldReads));

    public bool IsReplaced(CilMethodBody body, int argument)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions.Where((instruction, index) =>
            instruction.Operation == CilOperation.StoreArgument ||
            instruction.Operation == CilOperation.LoadArgumentAddress && !_fieldReads.ReadsFieldOnly(body, index)).Any(instruction =>
            ((CilOperand.Index)instruction.Operand).Value == argument);
    }
}
