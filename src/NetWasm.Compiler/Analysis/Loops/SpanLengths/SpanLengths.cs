// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.SpanLengths;

// A span's reference and length become two locals once the span is split, and nothing says which two belong together but their
// stores. Two that are only ever stored one right after the other, both from one span, always hold one span's: nothing
// enters between, nothing else writes either, and neither's address is taken.
internal sealed class SpanLengths(
    CilMethodBody method,
    ISpanStoreReader stores,
    IAddressTakenVariableFinder addresses) : ISpanLengths
{
    private readonly CilMethodBody _method = method ?? throw new ArgumentNullException(nameof(method));
    private readonly ISpanStoreReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IAddressTakenVariableFinder _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly Dictionary<int, SpanLocals?> _spans = [];
    private Stores? _all;

    // Found once, for the first loop that asks.
    private Stores All => _all ??= FindStores();

    public CilInstruction? Of(Element element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.Array is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var reference } } && Span(reference) is { } span &&
            span.Types.All(type => ElementwiseCil.Lane(type) == ElementwiseCil.Lane(element.Type))
                ? ElementwiseCil.Instruction(CilOperation.LoadLocal, new CilOperand.Index(span.Length))
                : null;
    }

    private SpanLocals? Span(int reference)
    {
        if (_spans.TryGetValue(reference, out var known)) return known;
        // A copy of a copy of itself is no span's.
        _spans[reference] = null;
        return _spans[reference] = Read(reference);
    }

    private SpanLocals? Read(int reference)
    {
        var read = All.To(reference).Select(store => _stores.Read(All.Code, store)).ToArray();
        if (read is not [{ Length: var length }, ..] || All.To(length).Length != read.Length || All.IsAddressed(reference) || All.IsAddressed(length)) return null;
        var types = new List<CliTypeIdentity>();
        foreach (var store in read)
        {
            if (store is null || store.Length != length || store.MayThrow && !_method.ExceptionRegions.IsEmpty || All.IsEntered(store.Code)) return null;
            if (store.Type is { } type) types.Add(type);
            if (store.Copied is not { } copied) continue;
            if (Span(copied.Reference) is not { } source || source.Length != copied.Length) return null;
            types.AddRange(source.Types);
        }
        return new(length, types);
    }

    private Stores FindStores()
    {
        CilInstruction[] code = [.. _method.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop)];
        return new(code, Enumerable.Range(0, code.Length).Where(index => code[index].Operation == CilOperation.StoreLocal)
                .ToLookup(index => ((CilOperand.Index)code[index].Operand).Value),
            Entries(_method.Instructions), _addresses.Find(_method.Instructions));
    }

    // How many branches go to each offset.
    private static Dictionary<int, int> Entries(IEnumerable<CilInstruction> code) =>
        code.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>().CountBy(static target => target.Offset).ToDictionary();

    // The method without its nops, where it stores each local, and how many branches go to each offset.
    private sealed record Stores(CilInstruction[] Code, ILookup<int, int> ByLocal, Dictionary<int, int> Branches, HashSet<(bool Argument, int Index)> Addressed)
    {
        public int[] To(int local) => [.. ByLocal[local]];

        public bool IsAddressed(int local) => Addressed.Contains((false, local));

        // Whether a branch that is none of the instructions goes past the first of them, to one of them or a nop between.
        public bool IsEntered(IReadOnlyList<CilInstruction> code)
        {
            var own = Entries(code);
            return Enumerable.Range(code[0].Offset + 1, code[^1].Offset - code[0].Offset)
                .Any(offset => Branches.GetValueOrDefault(offset) > own.GetValueOrDefault(offset));
        }
    }

    // The local with the length, and the element types of the spans the two locals may hold.
    private sealed record SpanLocals(int Length, List<CliTypeIdentity> Types);
}
