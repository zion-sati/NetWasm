// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// Finds no address in a frame: the maps of the tests that use it keep every address.
internal sealed class NoFrameAddresses : IFrameAddressFinder
{
    public ImmutableDictionary<int, ImmutableHashSet<RootSource>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets) =>
        ImmutableDictionary<int, ImmutableHashSet<RootSource>>.Empty;
}
