// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Decorator: a span's reference and its length go to locals together or stay in memory together, so a loop that checks an
// index against the length reads both from one place. The same holds for any struct with a byref field.
internal sealed class WholeSpanFieldFinder(
    ILoopFieldFinder finder,
    IFieldPathComparer paths,
    ITypeRepository types,
    IFieldRepository fields) : ILoopFieldFinder
{
    private readonly ILoopFieldFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));
    private readonly IFieldPathComparer _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public ImmutableArray<LoopField> Find(LoopFieldMethod method, RoslynLoop loop)
    {
        var found = _finder.Find(method, loop);
        return found.Any(HasByRef) ? [.. found.Where(field => !HasByRef(field) || IsReadWhole(method, loop, field, found))] : found;
    }

    private bool HasByRef(LoopField field) => _types
        .GetTypeDefinition(_fields.GetField(CilOperands.FieldKey(field.Path.Fields[^1])).DeclaringType).Fields
        .Any(key => _fields.GetField(key).SignatureType.StackKind == CliValueKind.ManagedAddress);

    // Whether every read the loop makes of a field of the struct the field is in comes from a local. A read of the whole
    // struct takes all its fields from memory at once.
    private bool IsReadWhole(LoopFieldMethod method, RoslynLoop loop, LoopField field, ImmutableArray<LoopField> found)
    {
        var holder = new FieldPath(field.Path.Fields[..^1]);
        var local = found.SelectMany(static other => other.Reads).ToHashSet();
        return !Enumerable.Range(loop.Jump + 1, loop.End - loop.Jump).Any(index => !local.Contains(index) &&
            method.Uses.TryGetValue(index, out var uses) &&
            uses.Any(use => use.Kind == StructFieldUseKind.Read && use.Variable == field.Variable &&
                use.Path.Fields.Length > holder.Fields.Length && _paths.Compare(use.Path, holder) != FieldPathRelation.Apart));
    }
}
