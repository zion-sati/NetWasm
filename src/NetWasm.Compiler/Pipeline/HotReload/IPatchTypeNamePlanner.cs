// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IPatchTypeNamePlanner
{
    // The names a patch gives the types by a call of the function that takes them, in the room from the first address to the
    // last; null when they do not fit.
    PatchSymbolNames? Plan(ImmutableArray<RuntimeTypeSymbol> types, int receiver, int nextAddress, int endAddress);
}
