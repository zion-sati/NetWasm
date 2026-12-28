// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// A field qualifies when nothing keeps its address before the loop is left and an iteration can go by without anything but
// a plain store changing it: a field read again on every iteration gains nothing. What may change it must not throw into a
// handler in the loop, which would skip the read after it.
//
// What holding saves is the wait of a load for the store before it. Where a loop only reads a struct that a call in it may
// change, nothing waits, and a register for each field costs more than its load.
internal sealed class LoopFieldFinder(
    IFieldPathComparer paths,
    IAccessedFieldReader fields,
    IRareLoopInstructionFinder rare,
    ICaughtInstructionFinder caught,
    IFieldWriteBackFinder writeBacks) : ILoopFieldFinder
{
    // More fields than this are more locals than registers to keep them in.
    internal const int MaximumFields = 8;

    private readonly IFieldPathComparer _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IRareLoopInstructionFinder _rare = rare ?? throw new ArgumentNullException(nameof(rare));
    private readonly ICaughtInstructionFinder _caught = caught ?? throw new ArgumentNullException(nameof(caught));
    private readonly IFieldWriteBackFinder _writeBacks = writeBacks ?? throw new ArgumentNullException(nameof(writeBacks));

    public ImmutableArray<LoopField> Find(LoopFieldMethod method, RoslynLoop loop)
    {
        ArgumentNullException.ThrowIfNull(method);
        var candidates = Candidates(method, loop);
        if (candidates.Count == 0) return [];
        var skipped = _rare.Find(method, loop);
        var caught = _caught.Find(method.Body, loop);
        var known = candidates
            .Select(candidate => Complete(method, loop, candidate))
            .Where(field => field.Reloads.All(index => skipped[index - loop.Jump - 1] && !caught[index - loop.Jump - 1]))
            .ToImmutableArray();
        var held = known.Where(field => field.Reloads.IsEmpty || StoresTo(field.Variable, known)).ToImmutableArray();
        return [.. held.Select(field => field with { WriteBacks = _writeBacks.Find(method, loop, field, held, skipped) })];
    }

    private static bool StoresTo(int variable, ImmutableArray<LoopField> fields) =>
        fields.Any(field => field.Variable == variable && !field.Stores.IsEmpty);

    // The fields the loop loads that a local can hold, of structs nothing keeps an address in and of objects no one else has
    // that are there ahead of the loop, with their loads.
    private List<LoopField> Candidates(LoopFieldMethod method, RoslynLoop loop)
    {
        var found = new List<LoopField>();
        for (var index = loop.Jump + 1; index <= loop.End; index++)
        {
            // An address goes to a load once, so a load has one use.
            if (method.Body.Instructions[index].Operation != CilOperation.LoadField || IsPrefixed(method, index) ||
                !method.Uses.TryGetValue(index, out var uses))
            {
                continue;
            }
            var (variable, path) = (uses[0].Variable, uses[0].Path);
            var known = found.FindIndex(field => field.Variable == variable && _paths.Compare(field.Path, path) == FieldPathRelation.Same);
            if (known >= 0)
            {
                found[known] = found[known] with { Reads = found[known].Reads.Add(index) };
            }
            else if (found.Count < MaximumFields &&
                _fields.Read(method.Body.Instructions[index]).Type is var type && IsScalar(type) &&
                method.Kept[variable].All(kept => RunsAfter(method, loop, kept)) &&
                method.Owners[variable].Contains(loop))
            {
                found.Add(new(variable, path, type, [index], [], []));
            }
        }
        return found;
    }

    // Whether the instruction runs only once the loop is left for good.
    private static bool RunsAfter(LoopFieldMethod method, RoslynLoop loop, int instruction) =>
        instruction > loop.End && method.EarliestReturns[loop.End] > loop.Jump;

    private LoopField Complete(LoopFieldMethod method, RoslynLoop loop, LoopField field)
    {
        var stores = ImmutableArray.CreateBuilder<int>();
        var reloads = ImmutableArray.CreateBuilder<int>();
        for (var index = loop.Jump + 1; index <= loop.End; index++)
        {
            if (Stores(method, index, field)) stores.Add(index);
            else if (Changes(method, index, field)) reloads.Add(index);
        }
        return field with { Stores = stores.ToImmutable(), Reloads = reloads.ToImmutable() };
    }

    // A plain store of a value of the field's own kind, which a full-width field keeps as it is.
    private bool Stores(LoopFieldMethod method, int index, LoopField field) =>
        method.Body.Instructions[index].Operation == CilOperation.StoreField && !IsPrefixed(method, index) &&
        method.Uses.TryGetValue(index, out var uses) &&
        uses.Any(use => use.Kind == StructFieldUseKind.Written && use.Variable == field.Variable &&
            _paths.Compare(use.Path, field.Path) == FieldPathRelation.Same) &&
        method.Stacks[method.Body.Instructions[index].Offset][^1] == field.Type.StackKind &&
        PrimitiveStorageWidths.Of(field.Type) is not ("u1" or "i1" or "u2" or "i2");

    private bool Changes(LoopFieldMethod method, int index, LoopField field) =>
        method.Body.Instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
            local == field.Variable ||
        method.Uses.TryGetValue(index, out var uses) &&
            uses.Any(use => use.Kind != StructFieldUseKind.Read && use.Variable == field.Variable &&
                _paths.Compare(use.Path, field.Path) != FieldPathRelation.Apart);

    // The loop's jump comes before each of its instructions.
    private static bool IsPrefixed(LoopFieldMethod method, int index) =>
        method.Body.Instructions[index - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned;

    private static bool IsScalar(CliTypeIdentity type) =>
        type.Shape != CliTypeShape.Modified &&
        type.StackKind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt or
            CliValueKind.ManagedReference or CliValueKind.ManagedAddress;
}
