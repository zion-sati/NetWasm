// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class SwitchCaseReader : ISwitchCaseReader
{
    public SwitchCases Read(ImmutableArray<CilInstruction> instructions)
    {
        var cases = new Dictionary<int, SwitchCase>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var count = LoweredSwitchChain.CaseCount(instructions, index);
            for (var number = 0; number < count; number++)
            {
                cases.Add(instructions[index + number * LoweredSwitchChain.CaseLength].Offset, new(index, number, count));
            }
            // The loop goes on past the chain's final pop, which starts no chain.
            index += count * LoweredSwitchChain.CaseLength;
        }
        return new(cases);
    }
}
