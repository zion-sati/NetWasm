// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Analysis.Constants.NonNullBlocks;

internal sealed class NonNullNeedsResolver : INonNullNeedsResolver
{
    // What a direct call's result needs, its callee alone, made once a callee: most calls are direct, and bodies are
    // solved on all cores.
    private readonly ConcurrentDictionary<string, ImmutableHashSet<string>> _callees = new(StringComparer.Ordinal);

    // What a field's value needs, the field alone, made once a field.
    private readonly ConcurrentDictionary<EntityKey, ImmutableHashSet<string>> _fields = new();

    public ImmutableHashSet<string>? Resolve(MethodInstanceModel caller, ImmutableArray<CilInstruction> block, int position,
        MethodInstanceModel target, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        if (target.Signature.ReturnType != CliValueKind.ManagedReference) return null;
        if (NonNullCalls.Direct(block, position, target))
        {
            return _callees.GetOrAdd(target.CanonicalName, static name => ImmutableHashSet.Create(StringComparer.Ordinal, name));
        }
        return NonNullCalls.Sources(caller, block, position, target, sites) is { Length: <= NonNullValueFlow.MaximumSources } known
            ? ImmutableHashSet.CreateRange(StringComparer.Ordinal, known)
            : null;
    }

    public ImmutableHashSet<string> Resolve(EntityKey field) =>
        _fields.GetOrAdd(field, static key => ImmutableHashSet.Create(StringComparer.Ordinal, NonNullFlow.FieldNeed(key)));
}
