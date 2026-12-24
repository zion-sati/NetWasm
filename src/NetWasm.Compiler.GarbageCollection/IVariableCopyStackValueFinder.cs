// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public interface IVariableCopyStackValueFinder
{
    // For each of the given instructions, the evaluation stack slots it starts with (counted from the bottom) that hold
    // a copy of a local or an argument, by slot: the value an ldloc or ldarg pushed, which the variable still holds.
    ImmutableDictionary<int, ImmutableDictionary<int, RootSource>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets);
}
