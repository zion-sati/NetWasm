// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;

namespace NetWasm.Compiler.Analysis.Loops.CheckedSpans;

// `if ((uint)i >= (uint)length) goto rare; Unsafe.Add(ref span, (nuint)(uint)i)`, as `span[i]` compiles to. The place is not
// the loop's own counter, whose range the loop's test gives, but one that only this check holds within the span, such as how
// many elements a builder has. No branch lands from the loads the check compares to the access, so what the check compared is
// what the access adds. The loop may read the span and its length from copies it makes of them; the locals it copies are what
// a test ahead of it reads.
internal sealed class CheckedSpanAccessFinder(
    IRuntimeIntrinsicRegistry intrinsics, ILocalMethodReader methods, ILocalLoadReader loads) : ICheckedSpanAccessFinder
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly ILocalMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILocalLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));

    public IReadOnlyDictionary<int, ImmutableArray<CheckedSpanAccess>> Find(
        CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<ShapedLoop> loops)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(loops);
        var candidates = loops.Select(loop => (loop.Head, Candidates: Candidates(layout, loop).ToArray()))
            .Where(static pair => pair.Candidates.Length > 0).ToArray();
        if (candidates.Length == 0) return ImmutableDictionary<int, ImmutableArray<CheckedSpanAccess>>.Empty;

        var method = _methods.Read(body);
        var written = loops.ToDictionary(static loop => loop.Head, loop => Locals(Code(layout, loop), CilOperation.StoreLocal));
        var read = loops.SelectMany(loop => Locals(Code(layout, loop), CilOperation.LoadLocal)).Where(local => !method.Hidden.Contains(local)).ToHashSet();
        var held = _loads.Read(method, read).Loads.Values.SelectMany(static local => local).ToDictionary(static load => load.Offset);
        var found = new Dictionary<int, ImmutableArray<CheckedSpanAccess>>();
        foreach (var (head, accesses) in candidates)
        {
            var proven = accesses.Select(access => Prove(layout, method, held, written[head], access)).OfType<CheckedSpanAccess>().ToImmutableArray();
            if (!proven.IsEmpty) found.Add(head, proven);
        }
        return found;
    }

    // The accesses of the shape with the check nearest ahead of each. The loads of a pair push what the instruction compares
    // or adds.
    private IEnumerable<Candidate> Candidates(MethodBranchLayout layout, ShapedLoop loop)
    {
        var code = layout.Instructions;
        (int Place, int Length)? check = null;
        for (var index = loop.Head; index <= loop.Back; index++)
        {
            if (code[index].Operation == CilOperation.BranchIfGreaterThanOrEqualUnsigned)
            {
                check = Pair(code, loop, index);
            }
            else if (check is { } passed && ByRefInstructions.Intrinsic(_intrinsics, code[index]) == RuntimeIntrinsic.UnsafeAdd &&
                Previous(code, loop, index) is { } converted && code[converted].Operation == CilOperation.ConvertNativeUInt &&
                Pair(code, loop, converted) is { } added && layout.LandedBefore[index + 1] == layout.LandedBefore[passed.Place + 1])
            {
                yield return new(index, added.First, added.Second, passed.Place, passed.Length);
            }
        }
    }

    private static CheckedSpanAccess? Prove(
        MethodBranchLayout layout, LocalMethod method, Dictionary<int, LocalLoad> held, HashSet<int> written, Candidate access)
    {
        LocalLoad? Held(int index) => held.TryGetValue(layout.Instructions[index].Offset, out var load) ? load : null;
        bool IsInt(int index) => method.Ints.Contains(Local(layout.Instructions[index]));
        return IsInt(access.Place) && IsInt(access.Compared) && IsInt(access.Length) &&
            Held(access.Compared) is { } compared && Held(access.Place) is { } place && IsTheSame(layout, access, compared, place) &&
            Held(access.Span) is { } span && Kept(Holding(layout, access.Span, span), written) is { } first &&
            Held(access.Length) is { } length && Kept(Holding(layout, access.Length, length), written) is { } count
                ? new(access.Index, first, count, ByRefInstructions.Method(layout.Instructions[access.Index]).MethodArguments[0])
                : null;
    }

    // Whether a local that held what the check compared still holds it where the access adds that.
    private static bool IsTheSame(MethodBranchLayout layout, Candidate access, LocalLoad compared, LocalLoad place)
    {
        var stored = Locals(layout.Instructions[access.Compared..access.Place], CilOperation.StoreLocal);
        return Holding(layout, access.Compared, compared).Intersect(Holding(layout, access.Place, place)).Any(local => !stored.Contains(local));
    }

    // The locals that hold what this load of a local gives.
    private static IEnumerable<int> Holding(MethodBranchLayout layout, int index, LocalLoad load) =>
        load.Others.Where(static other => other is { Source: not null, Added: 0 }).Select(static other => other.Source!.Value)
            .Prepend(Local(layout.Instructions[index]));

    // One that the loop leaves alone.
    private static int? Kept(IEnumerable<int> holding, HashSet<int> written) => holding.Where(local => !written.Contains(local)).Cast<int?>().FirstOrDefault();

    private static (int First, int Second)? Pair(ImmutableArray<CilInstruction> code, ShapedLoop loop, int index) =>
        Previous(code, loop, index) is { } second && code[second].Operation == CilOperation.LoadLocal &&
        Previous(code, loop, second) is { } first && code[first].Operation == CilOperation.LoadLocal
            ? (first, second)
            : null;

    private static int? Previous(ImmutableArray<CilInstruction> code, ShapedLoop loop, int index)
    {
        do index--;
        while (index >= loop.Head && code[index].Operation == CilOperation.Nop);
        return index >= loop.Head ? index : null;
    }

    private static ImmutableArray<CilInstruction> Code(MethodBranchLayout layout, ShapedLoop loop) => layout.Instructions[loop.Head..(loop.Back + 1)];

    private static HashSet<int> Locals(ImmutableArray<CilInstruction> code, CilOperation operation) =>
        [.. code.Where(instruction => instruction.Operation == operation).Select(Local)];

    private static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;

    // Where the access and the loads it and its check read are.
    private readonly record struct Candidate(int Index, int Span, int Place, int Compared, int Length);
}
