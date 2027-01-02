// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectReplacementWriter(
    ILocalZeroingWriter zeroes,
    IAllocationReplacementBuilder allocations,
    IObjectUseReplacementBuilder uses,
    IReplacedInstructionSplicer splicer) : IObjectReplacementWriter
{
    private readonly ILocalZeroingWriter _zeroes = zeroes ?? throw new ArgumentNullException(nameof(zeroes));
    private readonly IAllocationReplacementBuilder _allocations = allocations ?? throw new ArgumentNullException(nameof(allocations));
    private readonly IObjectUseReplacementBuilder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IReplacedInstructionSplicer _splicer = splicer ?? throw new ArgumentNullException(nameof(splicer));

    public CilMethodBody Write(CilMethodBody body, IReadOnlyList<ReplaceableObject> objects)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(objects);
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var locals = body.Locals.ToBuilder();
        int AddLocal(CliTypeIdentity type)
        {
            locals.Add(type.StackKind);
            localTypes.Add(type);
            return localTypes.Count - 1;
        }

        var replaced = new Dictionary<int, ImmutableArray<(CilOperation Operation, CilOperand Operand)>>();
        foreach (var replacement in objects)
        {
            // In metadata order: the map's own order follows its keys' hashes, which differ from one
            // process to the next, and the locals' numbering is the emitted code's.
            var fields = replacement.Fields
                .OrderBy(static pair => pair.Key.Assembly.Name, StringComparer.Ordinal)
                .ThenBy(static pair => pair.Key.MetadataToken)
                .ToImmutableArray();
            var firstField = localTypes.Count;
            var fieldLocals = fields.ToDictionary(static pair => pair.Key, pair => new FieldLocal(AddLocal(pair.Value), pair.Value));
            // A new object's fields start at zero.
            var fieldsOnly = body with
            {
                LocalSignatureTypes = [.. fields.Select(static pair => pair.Value)],
                Locals = [.. fields.Select(static pair => pair.Value.StackKind)],
            };
            var zeroed = _zeroes.Zero(fieldsOnly, Enumerable.Range(0, fields.Length), firstField).ToImmutableArray();
            foreach (var allocation in replacement.Allocations)
            {
                var arguments = allocation.Constructor.Signature.ParameterSignatureTypes.Select(AddLocal).ToImmutableArray();
                replaced[allocation.Index] = _allocations.Build(allocation, arguments, zeroed, fieldLocals);
                // The store of the object into its local.
                replaced[allocation.Index + 1] = [(CilOperation.Nop, new CilOperand.None())];
            }
            foreach (var use in replacement.Uses)
            {
                replaced[use.Load] = [(CilOperation.Nop, new CilOperand.None())];
                replaced[use.Consumer] = _uses.Build(use, body.Instructions[use.Consumer], fieldLocals);
            }
        }
        return _splicer.Splice(
            body with { LocalSignatureTypes = localTypes.ToImmutable(), Locals = locals.ToImmutable() }, replaced);
    }
}
