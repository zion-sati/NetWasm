// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// The value can wait when the loop is left only past its last branch, where one store writes it, and when no handler can
// read the struct after a throw. It waits for nothing when every iteration needs it, and a reference does not wait: the
// collector finds it in the struct. Nor does a field that shares bytes with another the loop holds, which takes its value
// from memory again right after this one's store. Nor does an object's field, ever: each store goes to the object where the
// program has it. So the object is as the program left it for all that can see it: a method it is passed to, a collection, a
// handler after a throw, code the loop leaves for from its middle or its end, and a finalizer.
internal sealed class FieldWriteBackFinder(IFieldPathComparer paths) : IFieldWriteBackFinder
{
    private readonly IFieldPathComparer _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public ImmutableArray<int>? Find(LoopFieldMethod method, RoslynLoop loop, LoopField field, ImmutableArray<LoopField> held, bool[] skippable)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(skippable);
        var inside = Enumerable.Range(loop.Jump + 1, loop.End - loop.Jump);
        if (field.Stores.IsEmpty || !method.Body.ExceptionRegions.IsEmpty ||
            method.Body.LocalSignatureTypes[field.Variable].StackKind == CliValueKind.ManagedReference ||
            field.Type.StackKind is CliValueKind.ManagedReference or CliValueKind.ManagedAddress ||
            held.Any(other => Overlap(field, other)) || inside.Any(index => Leaves(method, loop, index)))
        {
            return null;
        }
        var needed = inside.Where(index => Needs(method, index, field)).ToImmutableArray();
        return needed.All(index => skippable[index - loop.Jump - 1])
            ? [.. needed.Select(index => CilPrefixes.FirstOf(method.Body.Instructions, index))]
            : null;
    }

    private static bool Leaves(LoopFieldMethod method, RoslynLoop loop, int index) =>
        method.Body.Instructions[index].Operand is CilOperand.BranchTarget &&
        (method.Layout.Targets[index] <= loop.Jump || method.Layout.Targets[index] > loop.End);

    private bool Overlap(LoopField field, LoopField other) => other.Variable == field.Variable &&
        _paths.Compare(other.Path, field.Path) == FieldPathRelation.Overlapping;

    private bool Needs(LoopFieldMethod method, int index, LoopField field) =>
        !field.Reads.Contains(index) && !field.Stores.Contains(index) &&
        (method.Body.Instructions[index] is { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
            local == field.Variable ||
        method.Uses.TryGetValue(index, out var uses) && uses.Any(use => use.Variable == field.Variable &&
            _paths.Compare(use.Path, field.Path) != FieldPathRelation.Apart));
}
