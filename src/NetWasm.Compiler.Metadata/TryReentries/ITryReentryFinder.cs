// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface ITryReentryFinder
{
    // Each leave, by its offset, from a catch or filter handler to an instruction of that handler's own try, directly in
    // it or at the start of a try nested in it.
    IReadOnlyDictionary<int, TryReentry> Find(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> regions);
}
