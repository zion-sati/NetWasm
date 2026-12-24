// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// The struct locals of a body that take another struct type, and the instructions that change with them.
internal sealed record StructViewRetype(
    ImmutableArray<(int Local, CliTypeIdentity Type)> Locals,
    ImmutableArray<(int Index, CilInstruction Instruction)> Edits)
{
    public static StructViewRetype None { get; } = new([], []);
}

internal interface IStructViewLocalFinder
{
    // The struct locals the body uses only as another struct type of their size, and what retyping them changes.
    StructViewRetype Find(CilMethodBody body, ValidatedControlFlowGraph validated, StackValueOrigins origins);
}

// A struct local of type A that the body reads and writes only as a struct B of the same plain size (PlainStructSizes),
// as CoreLib's Matrix4x4 and Matrix3x2 temporaries are only views of their Impl, holds the same bytes typed as B: every
// use of it is one the reader (IStructViewUseReader) finds a retype changes as it should, and the copies its uses
// record join it to locals that take B with it. Any other use keeps the local, and every local a copy joins it to, as
// it is. So does a group with views of more than one type, none at all, or a type another group takes, which would
// retype the B local a view load reads. The struct replacer then splits a retyped local as any local of B.
internal sealed class StructViewLocalFinder(IStructViewUseReader reader, IPlainStructSizes sizes)
    : IStructViewLocalFinder
{
    private readonly IStructViewUseReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IPlainStructSizes _sizes = sizes ?? throw new ArgumentNullException(nameof(sizes));

    public StructViewRetype Find(CilMethodBody body, ValidatedControlFlowGraph validated, StackValueOrigins origins)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(origins);
        var read = new StructViewBody(body, validated, origins);
        var uses = new Dictionary<int, StructViewLocalUses>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index] is not
                {
                    Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                })
            {
                continue;
            }
            if (!uses.TryGetValue(local, out var found)) uses[local] = found = new StructViewLocalUses();
            if (!found.Kept && !_reader.Read(read, index, local, found)) found.Kept = true;
        }

        var groups = Groups(uses);
        var retyped = new List<(ImmutableArray<int> Members, CliTypeIdentity Type)>();
        foreach (var members in groups)
        {
            if (Target(body, uses, members) is { } target) retyped.Add((members, target));
        }
        // A group whose type another group takes would retype the local that group's view loads read.
        var targets = retyped.Select(static group => group.Type).ToHashSet();
        retyped.RemoveAll(group => targets.Contains(body.LocalSignatureTypes[group.Members[0]]));
        if (retyped.Count == 0) return StructViewRetype.None;

        var locals = ImmutableArray.CreateBuilder<(int, CliTypeIdentity)>();
        var edits = ImmutableArray.CreateBuilder<(int, CilInstruction)>();
        foreach (var (members, type) in retyped)
        {
            foreach (var member in members)
            {
                locals.Add((member, type));
                var local = uses[member];
                edits.AddRange(local.Dropped.Select(index => (index, Nop(body.Instructions[index]))));
                edits.AddRange(local.Clears.Select(index =>
                    (index, body.Instructions[index] with { Operand = new CilOperand.TypeIdentity(type) })));
                foreach (var load in local.Loads)
                {
                    edits.Add((load.View, Nop(body.Instructions[load.View])));
                    if (load.LocalAddress is { } address)
                    {
                        edits.Add((address, body.Instructions[address] with { Operation = CilOperation.LoadLocal }));
                        edits.Add((load.Load, Nop(body.Instructions[load.Load])));
                    }
                    else
                    {
                        edits.Add((load.Load, body.Instructions[load.Load] with { Operand = new CilOperand.TypeIdentity(type) }));
                    }
                }
            }
        }
        return new(locals.ToImmutable(), edits.ToImmutable());
    }

    // The type a group of copied locals takes: the one type B every view in it reads and every view load into it reads
    // from, of the locals' own size, where no local is kept and some view reads it.
    private CliTypeIdentity? Target(CilMethodBody body, Dictionary<int, StructViewLocalUses> uses, ImmutableArray<int> members)
    {
        var type = body.LocalSignatureTypes[members[0]];
        if (members.Any(member => uses[member].Kept || !body.LocalSignatureTypes[member].Equals(type))) return null;
        var targets = members.SelectMany(member => uses[member].Targets).Distinct().ToArray();
        if (targets is not [var target] || target.Equals(type) || !members.Any(member => uses[member].Dropped.Count > 0))
            return null;
        return _sizes.Size(type) is { } size && _sizes.Size(target) == size ? target : null;
    }

    // The locals copies join, each group in order of its first local.
    private static List<ImmutableArray<int>> Groups(Dictionary<int, StructViewLocalUses> uses)
    {
        var parents = uses.Keys.ToDictionary(static local => local, static local => local);
        int Root(int local)
        {
            while (parents[local] != local) local = parents[local] = parents[parents[local]];
            return local;
        }
        foreach (var (local, found) in uses)
        {
            // A copy's other local has a use of its own (the ldloc or stloc), so it is one of the locals.
            foreach (var other in found.Copies)
            {
                var (left, right) = (Root(local), Root(other));
                if (left != right) parents[Math.Max(left, right)] = Math.Min(left, right);
            }
        }
        return [.. uses.Keys.Order().GroupBy(Root).Select(static group => group.ToImmutableArray())];
    }

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
