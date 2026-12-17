// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// What FieldWriteCollector collects, kept per closed generic instantiation (InstantiationFieldWrites), so a field
// one instantiation writes still reads as its default in the others: List<T>._size is written for the lists a program
// adds to, not for System.Text.Json's list of derived types when no type declares one.
internal sealed class InstantiationFieldWriteCollector(IFieldRepository fields) : IInstantiationFieldWriteCollector
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public InstantiationFieldWrites Collect(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var everywhere = roots.Fields.ToImmutableHashSet().ToBuilder();
        everywhere.UnionWith(program.FieldDescriptors.Values.Select(field => field.Definition.Key));
        var someInstantiation = ImmutableHashSet.CreateBuilder<EntityKey>();
        var instantiations = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var body in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            var instructions = body.Body.Instructions;
            HashSet<int>? entered = null;
            for (var index = 0; index < instructions.Length; index++)
            {
                if (!FieldWrites.Writes(body.Body, index, ref entered)) continue;
                var operand = instructions[index].Operand;
                var definition = _fields.GetField(CilOperands.FieldKey(operand)).Key;
                if (InstantiationFieldWrites.Instantiation(operand) is { } instance)
                {
                    someInstantiation.Add(definition);
                    instantiations.Add(instance.CanonicalName);
                }
                else
                {
                    everywhere.Add(definition);
                }
            }
        }
        return new(everywhere.ToImmutable(), someInstantiation.ToImmutable(), instantiations.ToImmutable());
    }
}
