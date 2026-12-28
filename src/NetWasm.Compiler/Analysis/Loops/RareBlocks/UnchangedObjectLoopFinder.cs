// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// Decorator for loads of an object's fields. The move makes them once more behind the loop, and after the step and the test
// instead of ahead of those. With the same object in the local all through the loop they can't throw there, since the loads
// ahead of the loop didn't. What the step and the test store, which is locals, is no object's field either. A reference to a
// struct could be to one of those locals.
internal sealed class UnchangedObjectLoopFinder(IRareBlockLoopFinder finder, IAddressTakenVariableFinder addressTaken) : IRareBlockLoopFinder
{
    private readonly IRareBlockLoopFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public RareBlockLoops? Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (_finder.Find(body) is not { } found) return null;
        var addressed = _addressTaken.Find(body.Instructions);
        ImmutableArray<RareBlockLoop> unchanged = [.. found.Loops.Where(loop => AreUnchanged(body, loop, addressed))];
        return unchanged.IsEmpty ? null : found with { Loops = unchanged };
    }

    private static bool AreUnchanged(CilMethodBody body, RareBlockLoop loop, HashSet<(bool Argument, int Index)> addressed)
    {
        var objects = loop.Loads.Select(static load => load.Variable).ToHashSet();
        return objects.All(local => body.LocalSignatureTypes[local].StackKind == CliValueKind.ManagedReference && !addressed.Contains((false, local))) &&
            !Enumerable.Range(loop.Loop.Jump + 1, loop.Loop.End - loop.Loop.Jump).Any(index =>
                body.Instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } && objects.Contains(stored));
    }
}
