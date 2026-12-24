// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// The fields, static and instance, that may hold something other than their default: every field reachable code
// stores to or takes the address of, and every field the host or reflection can reach. An address
// taken only to be dropped, as a fold leaves to keep its owner's initialization, writes nothing.
internal sealed class FieldWriteCollector(IFieldRepository fields, IFieldWriteFinder writes) : IFieldWriteCollector
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldWriteFinder _writes = writes ?? throw new ArgumentNullException(nameof(writes));

    public ImmutableHashSet<EntityKey> Collect(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var written = roots.Fields.ToImmutableHashSet().ToBuilder();
        written.UnionWith(program.FieldDescriptors.Values.Select(field => field.Definition.Key));
        foreach (var body in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            var instructions = body.Body.Instructions;
            foreach (var index in _writes.Find(body.Body))
            {
                written.Add(_fields.GetField(CilOperands.FieldKey(instructions[index].Operand)).Key);
            }
        }
        return written.ToImmutable();
    }
}
