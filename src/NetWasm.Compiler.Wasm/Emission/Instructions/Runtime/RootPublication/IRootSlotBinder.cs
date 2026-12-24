// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IRootSlotBinder
{
    // The root source each physical slot holds, none where it holds none. A source with no valid slot, or two sources
    // in one slot, are rejected before anything is published.
    ImmutableArray<RootSource?> Bind(MethodRootMap map, ImmutableArray<RootSource> roots);
}
