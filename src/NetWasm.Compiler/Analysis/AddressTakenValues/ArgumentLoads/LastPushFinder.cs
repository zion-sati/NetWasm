// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal sealed class LastPushFinder : ILastPushFinder
{
    public (int Start, int Pushed) Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int call, int arguments)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var (start, pushed) = (CilPrefixes.FirstOf(instructions, call), 0);
        while (start > 0 && !entries.Contains(instructions[start].Offset) &&
            (instructions[start - 1].Operation == CilOperation.Nop || pushed < arguments && Pushes(instructions[start - 1].Operation)))
        {
            start--;
            if (instructions[start].Operation != CilOperation.Nop) pushed++;
        }
        return (start, pushed);
    }

    private static bool Pushes(CilOperation operation) => operation is
        CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.LoadLocal or CilOperation.LoadLocalAddress or
        CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull;
}
