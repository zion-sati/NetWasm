// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

// Each iterator machine's IAsyncEnumerator<T>.MoveNextAsync and IAsyncDisposable.DisposeAsync; a machine without both has none.
internal sealed class AsyncIteratorMemberFinder : IAsyncIteratorMemberFinder
{
    private readonly IStateMachineKickoffFinder _iterators;

    public AsyncIteratorMemberFinder(
        IStateMachineKickoffFinder iterators)
    {
        _iterators = iterators ?? throw new ArgumentNullException(nameof(iterators));
    }

    public Dictionary<MethodDefinitionHandle, AsyncIteratorMember> Find(MetadataReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var members = new Dictionary<MethodDefinitionHandle, AsyncIteratorMember>();
        foreach (var iterator in _iterators.Find(reader).Values)
        {
            MethodDefinitionHandle moveNextAsync = default, disposeAsync = default;
            foreach (var candidate in reader.GetTypeDefinition(iterator.Machine).GetMethods())
            {
                var name = reader.GetString(reader.GetMethodDefinition(candidate).Name);
                if (name.EndsWith(".MoveNextAsync", StringComparison.Ordinal)) moveNextAsync = candidate;
                else if (name.EndsWith(".DisposeAsync", StringComparison.Ordinal)) disposeAsync = candidate;
            }
            if (moveNextAsync.IsNil || disposeAsync.IsNil) continue;
            members[moveNextAsync] = new(iterator.Machine, iterator.MoveNext, moveNextAsync, false);
            members[disposeAsync] = new(iterator.Machine, iterator.MoveNext, moveNextAsync, true);
        }
        return members;
    }
}
