// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal sealed class ExposedSlotFinder(IFieldAddressReadDecider fieldReads) : IExposedSlotFinder
{
    private readonly IFieldAddressReadDecider _fieldReads = fieldReads ?? throw new ArgumentNullException(nameof(fieldReads));

    public IReadOnlySet<(bool IsArgument, int Index)> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions
            .Where((instruction, index) => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress &&
                !_fieldReads.ReadsFieldOnly(body, index))
            .Select(static instruction => (instruction.Operation == CilOperation.LoadArgumentAddress,
                ((CilOperand.Index)instruction.Operand).Value))
            .ToHashSet();
    }
}
