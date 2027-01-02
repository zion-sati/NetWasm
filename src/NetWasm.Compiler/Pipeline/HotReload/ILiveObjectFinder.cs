// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ILiveObjectFinder
{
    // The instructions that push an object that was there before the constructor ran, or an address in one, as far as the code tells.
    ImmutableHashSet<int> Find(InitialValueCode code);
}
