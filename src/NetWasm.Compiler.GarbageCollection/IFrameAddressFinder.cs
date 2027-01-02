// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public interface IFrameAddressFinder
{
    // For each of the given instructions, the arguments, locals and evaluation stack slots that hold an address in a
    // method's frame, and never one in an object.
    ImmutableDictionary<int, ImmutableHashSet<RootSource>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets);
}
