// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IBlockLocalSlotSharer
{
    // The body with the locals that never hold a value from one block into another sharing slots by type.
    CilMethodBody Rewrite(CilMethodBody body);
}

// Debug IL gives every condition, and many other temporaries, a local of its own, and each local is one of the
// function's locals. An engine that keeps the locals' state at every branch and merge (V8 does, in both its tiers)
// then compiles a method in memory proportional to its locals times its blocks: a 20,000-arm else-if chain, each
// condition with its own temporary, takes V8 gigabytes and aborts it. A local whose every read follows a write in
// the same block never carries a value from one block into another, so locals of one type that never appear in the
// same block can be one local, as Release IL reuses its temporaries. A local whose address is taken, or that the
// signature pins, keeps its own.
internal sealed class BlockLocalSlotSharer(IShareableLocalFinder shareable, IBlockLocalAppearanceReader appearances,
    IBlockLocalSlotAssigner assigner, bool enabled) : IBlockLocalSlotSharer
{
    private readonly IShareableLocalFinder _shareable = shareable ?? throw new ArgumentNullException(nameof(shareable));
    private readonly IBlockLocalAppearanceReader _appearances = appearances ?? throw new ArgumentNullException(nameof(appearances));
    private readonly IBlockLocalSlotAssigner _assigner = assigner ?? throw new ArgumentNullException(nameof(assigner));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A proof names locals by their indices, so a body that carries one keeps them.
        if (!enabled || body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null) return body;
        // Without two candidates of one type nothing can share, and the graph is not built.
        if (_shareable.Find(body) is not { } locals) return body;
        var slots = _assigner.Assign(locals, _appearances.Read(body, locals));
        if (slots.Count == body.Locals.Length) return body;
        var instructions = body.Instructions.Select(instruction => instruction is
        {
            Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
            Operand: CilOperand.Index { Value: var local },
        }
            ? instruction with { Operand = new CilOperand.Index(slots.Index[local]) }
            : instruction);
        return body with
        {
            Instructions = [.. instructions],
            ExceptionRegions = [.. body.ExceptionRegions.Select(region => region.PassThroughLocal is { } local
                ? region with { PassThroughLocal = slots.Index[local] }
                : region)],
            Locals = [.. slots.First.Select(local => body.Locals[local])],
            LocalSignatureTypes = [.. slots.First.Select(local => body.LocalSignatureTypes[local])],
            PinnedLocals = [.. body.PinnedLocals.Select(local => slots.Index[local])],
        };
    }
}
