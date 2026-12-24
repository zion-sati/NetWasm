// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class SwitchChainSideEntryDetector : ISwitchChainSideEntryDetector
{
    private const int CaseLength = LoweredSwitchChain.CaseLength;

    public bool HasSideEntry(IReadOnlyDictionary<int, int> entries, IReadOnlyList<CilInstruction> instructions, int start, int cases)
    {
        for (var index = start + 1; index <= start + cases * CaseLength; index++)
        {
            var offset = instructions[index].Offset;
            // Each case's bne.un targets the next case: that is the chain's own edge.
            var internalEdge = (index - start) % CaseLength == 0 ? 1 : 0;
            if (entries.GetValueOrDefault(offset) > internalEdge)
            {
                return true;
            }
        }
        return false;
    }
}
