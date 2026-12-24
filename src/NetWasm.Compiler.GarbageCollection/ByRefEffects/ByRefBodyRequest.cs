// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// A body whose by-ref effects are read: the arguments that may alias an address, the effects of the methods it may call
// as they are known, and what names those methods.
internal sealed record ByRefBodyRequest(
    string Identity,
    ManagedMethodBody Method,
    ImmutableHashSet<int> Candidates,
    IEntryLookup<string, ManagedByRefMethodEffects> Effects,
    IReadOnlySet<string> Bodies,
    IReadOnlyDictionary<EntityKey, string> DirectIdentities,
    IReadOnlyDictionary<string, DispatchCallSiteModel> DispatchCallSites);
