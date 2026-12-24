// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class SingleEntryChecker : ISingleEntryChecker
{
    public bool Check(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> entries, int condition, int branch) =>
        entries.GetValueOrDefault(instructions[condition].Offset) == 1 &&
        Enumerable.Range(condition + 1, branch - condition).All(index => !entries.ContainsKey(instructions[index].Offset));
}
