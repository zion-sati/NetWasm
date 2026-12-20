// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IAddressTakenVariableFinder
{
    // The locals (Argument false) and arguments (Argument true) whose address the instructions take.
    ImmutableHashSet<(bool Argument, int Index)> Find(ImmutableArray<CilInstruction> instructions);
}

// A variable whose address is taken can change without a store to it, so a loop rewrite that follows its stores
// leaves it alone.
internal sealed class AddressTakenVariableFinder : IAddressTakenVariableFinder
{
    public ImmutableHashSet<(bool Argument, int Index)> Find(ImmutableArray<CilInstruction> instructions) =>
    [
        .. instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => (instruction.Operation == CilOperation.LoadArgumentAddress,
                ((CilOperand.Index)instruction.Operand).Value)),
    ];
}
