// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// Every constructor stores the field before anything can read it (IInitializedFieldFinder), and no object of its type is
// made without one, is finalized after one threw, or has the field's address taken.
internal sealed class AlwaysSetFieldFinder(
    IFieldRepository fields,
    IInstanceFieldDefaults defaults,
    IUnconstructedTypeFinder unconstructed,
    IInitializedFieldFinder initialized) : IAlwaysSetFieldFinder
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IInstanceFieldDefaults _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
    private readonly IUnconstructedTypeFinder _unconstructed = unconstructed ?? throw new ArgumentNullException(nameof(unconstructed));
    private readonly IInitializedFieldFinder _initialized = initialized ?? throw new ArgumentNullException(nameof(initialized));

    public IMembership<EntityKey> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(bodies);
        var addressed = new HashSet<EntityKey>();
        var loaded = new HashSet<EntityKey>();
        foreach (var instruction in bodies.SelectMany(static body => body.Body.Instructions))
        {
            if (instruction.Operation == CilOperation.LoadFieldAddress) addressed.Add(CilOperands.FieldKey(instruction.Operand));
            else if (instruction.Operation == CilOperation.LoadField) loaded.Add(CilOperands.FieldKey(instruction.Operand));
        }
        var partial = _unconstructed.Find(program);
        var candidates = loaded.Except(addressed).Select(_fields.GetField)
            .Where(field => !partial.Contains(field.DeclaringType) && _defaults.Default(field) is not null)
            .ToDictionary(static field => field.Key);
        return Lookups.Of(_initialized.Find(bodies, candidates).Keys.ToHashSet());
    }
}
