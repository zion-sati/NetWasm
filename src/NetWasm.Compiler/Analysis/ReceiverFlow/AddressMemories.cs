// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The memories each address of a body may point into (IAddressMemoryFinder): by node of its recorded uses, the memories
// and whether it may point into memory the body does not name.
internal sealed class AddressMemories(AddressUses uses, HashSet<AddressMemory>[] memories, bool[] unknown)
{
    internal (HashSet<AddressMemory> Memories, bool Unknown) Of(ImmutableArray<AddressOrigin> origins)
    {
        var found = new HashSet<AddressMemory>();
        var anywhere = false;
        foreach (var origin in origins)
        {
            if (origin is AddressOrigin.Memory { Value: var memory }) found.Add(memory);
            if (uses.Node(origin) is not { } node) continue;
            found.UnionWith(memories[node]);
            anywhere |= unknown[node];
        }
        return (found, anywhere || origins.IsDefaultOrEmpty);
    }
}
