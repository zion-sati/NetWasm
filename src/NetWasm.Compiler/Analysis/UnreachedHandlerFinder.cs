// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A catch (not a filter, whose code could run) or a fault handler whose protected block has only instructions that cannot throw. The
// handler of a region found inside that block does not run either, so it is no part of what the block does.
internal sealed class UnreachedHandlerFinder(INonThrowingInstructionClassifier quiet) : IUnreachedHandlerFinder
{
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));

    public ImmutableArray<CilExceptionRegion> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = new HashSet<CilExceptionRegion>();
        // A region inside another protects less code, so it is asked first.
        foreach (var region in body.ExceptionRegions.OrderBy(static region => region.TryLength))
        {
            if (region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Fault && CatchesNothing(body, region, found)) found.Add(region);
        }
        return [.. body.ExceptionRegions.Where(found.Contains)];
    }

    private bool CatchesNothing(CilMethodBody body, CilExceptionRegion region, HashSet<CilExceptionRegion> found) =>
        !body.ExceptionRegions.Any(other => !found.Contains(other) &&
            (other.TryOffset != region.TryOffset && region.Protects(other.TryOffset) || region.Protects(other.HandlerOffset))) &&
        ProtectedCode(body.Instructions, region).All(instruction => _quiet.Classify(instruction.Operation) || found.Any(inner => inner.Handles(instruction.Offset)));

    private static IEnumerable<CilInstruction> ProtectedCode(ImmutableArray<CilInstruction> instructions, CilExceptionRegion region)
    {
        var first = 0;
        for (var end = instructions.Length; first < end;)
        {
            var middle = (first + end) / 2;
            if (instructions[middle].Offset < region.TryOffset) first = middle + 1;
            else end = middle;
        }
        for (; first < instructions.Length && region.Protects(instructions[first].Offset); first++) yield return instructions[first];
    }
}
