// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// The local takes the field's value ahead of the loop's entry jump, with each store, and from memory again after each
// instruction that may have changed it there. A store writes memory as well, so the struct is whole wherever the loop
// leaves, throws or passes its address on, unless the field has a few places for that (IFieldWriteBackFinder).
internal sealed class LoopFieldWriter(IStackDepthFitter depths) : ILoopFieldWriter
{
    private readonly IStackDepthFitter _depths = depths ?? throw new ArgumentNullException(nameof(depths));

    public CilMethodBody Write(CilMethodBody body, IReadOnlyList<(RoslynLoop Loop, LoopField Field)> fields)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(fields);
        List<CilInstruction>[] replacements = [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        for (var added = 0; added < fields.Count; added++)
        {
            var (loop, field) = fields[added];
            var local = body.Locals.Length + added;
            ImmutableArray<CilInstruction> load =
                [.. Container(body, field), new(0, 1, CilOperation.LoadField, field.Path.Fields[^1]), Local(CilOperation.StoreLocal, local)];
            replacements[loop.Jump].InsertRange(0, load);
            foreach (var read in field.Reads) replacements[read] = [New(CilOperation.Pop), Local(CilOperation.LoadLocal, local)];
            foreach (var store in field.Stores)
            {
                if (field.WriteBacks is null) replacements[store].InsertRange(0, [New(CilOperation.Duplicate), Local(CilOperation.StoreLocal, local)]);
                else replacements[store] = [Local(CilOperation.StoreLocal, local), New(CilOperation.Pop)];
            }
            if (field.WriteBacks is { } places)
            {
                foreach (var place in places) replacements[place].InsertRange(0, Store(body, field, local));
                replacements[loop.End].AddRange(Store(body, field, local));
            }
            foreach (var reload in field.Reloads) replacements[reload].AddRange(load);
        }
        return _depths.Fit(RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = body.Locals.AddRange(fields.Select(static added => added.Field.Type.StackKind)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(fields.Select(static added => added.Field.Type)),
        });
    }

    private static ImmutableArray<CilInstruction> Store(CilMethodBody body, LoopField field, int local) =>
        [.. Container(body, field), Local(CilOperation.LoadLocal, local), new(0, 1, CilOperation.StoreField, field.Path.Fields[^1])];

    // What the field is read from: the struct's address, or the object.
    private static IEnumerable<CilInstruction> Container(CilMethodBody body, LoopField field) =>
        field.Path.Fields[..^1]
            .Select(static container => new CilInstruction(0, 1, CilOperation.LoadFieldAddress, container))
            .Prepend(Local(body.LocalSignatureTypes[field.Variable].StackKind == CliValueKind.ManagedReference
                ? CilOperation.LoadLocal : CilOperation.LoadLocalAddress, field.Variable));

    private static CilInstruction New(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static CilInstruction Local(CilOperation operation, int local) => new(0, 1, operation, new CilOperand.Index(local));
}
