// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ReplaceableObjectPlanner(
    IObjectLocalFinder locals,
    IObjectCopyReader copies,
    IObjectUseReader uses,
    IAccessedFieldReader fields,
    IReplaceableFieldClassifier replaceable,
    IObjectUseInterruptionDetector interruptions,
    IObjectFreshnessProver freshness) : IReplaceableObjectPlanner
{
    private readonly IObjectLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IObjectCopyReader _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IObjectUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IReplaceableFieldClassifier _replaceable = replaceable ?? throw new ArgumentNullException(nameof(replaceable));
    private readonly IObjectUseInterruptionDetector _interruptions = interruptions ??
        throw new ArgumentNullException(nameof(interruptions));
    private readonly IObjectFreshnessProver _freshness = freshness ?? throw new ArgumentNullException(nameof(freshness));

    public ReplaceableObject? Plan(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations)
    {
        ArgumentNullException.ThrowIfNull(method);
        var instructions = method.Body.Instructions;
        var stores = allocations.Select(static allocation => allocation.Index + 1).ToHashSet();
        var locals = _locals.Find(method, allocations);
        var uses = ImmutableArray.CreateBuilder<ObjectUse>();
        // A field's type is recorded once and must be one a local can hold.
        var fieldTypes = new Dictionary<EntityKey, CliTypeIdentity>();
        foreach (var store in allocations.SelectMany(static allocation => allocation.Stores))
        {
            fieldTypes.TryAdd(store.Field, store.Type);
        }
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operand is not CilOperand.Index { Value: var local } || !locals.Contains(local))
            {
                continue;
            }
            switch (instruction.Operation)
            {
                case CilOperation.LoadLocalAddress:
                    return null;
                // Only the allocations and copies store into the locals, and not in a
                // handler, whose effects the freshness walk does not follow out.
                case CilOperation.StoreLocal when method.InHandler[index] ||
                    !stores.Contains(index) && !(_copies.Read(method, index) is { } source && locals.Contains(source)):
                    return null;
                case CilOperation.LoadLocal:
                    if (_uses.Read(method, locals, index) is not { } use)
                    {
                        return null;
                    }
                    if (use.Field is { } field)
                    {
                        var accessed = _fields.Read(instructions[use.Consumer]);
                        if (!_replaceable.Classify(accessed))
                        {
                            return null;
                        }
                        fieldTypes.TryAdd(field, accessed.Type);
                    }
                    uses.Add(use);
                    break;
            }
        }
        var used = uses.ToImmutable();
        return !_interruptions.Detect(allocations, used) && _freshness.Proves(method, allocations, locals, used)
            ? new(allocations, used, fieldTypes.ToImmutableDictionary())
            : null;
    }
}
