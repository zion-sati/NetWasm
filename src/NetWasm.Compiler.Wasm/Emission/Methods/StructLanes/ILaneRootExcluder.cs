// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ILaneRootExcluder
{
    // Lanes and arguments read in place are no roots: a lane holds its value only where nothing can collect (the lanes'
    // whitelist), and an argument used only in the entry block before anything could collect is dead after it. Neither
    // has storage a publication could read a reference field through.
    MethodRootMap Exclude(MethodRootMap roots, ImmutableHashSet<int> laneLocals, ImmutableHashSet<int> confinedArguments);
}
