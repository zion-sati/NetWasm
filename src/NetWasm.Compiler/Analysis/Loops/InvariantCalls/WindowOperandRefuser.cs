// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class WindowOperandRefuser(IStackKindReader kinds) : IWindowOperandRefuser
{
    private readonly IStackKindReader _kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));

    public bool Refuses(CallHoistingState state, int index, HashSet<(bool Argument, int Index)> written) =>
        state.Instructions[index].Operation switch
        {
            CilOperation.LoadLocal => written.Contains((false, ((CilOperand.Index)state.Instructions[index].Operand).Value)),
            CilOperation.LoadArgument => written.Contains((true, ((CilOperand.Index)state.Instructions[index].Operand).Value)),
            // Only a floating division, which cannot throw.
            CilOperation.Divide => _kinds.Read(state, index - 1) is not (CliValueKind.F4 or CliValueKind.F8),
            _ => false,
        };
}
