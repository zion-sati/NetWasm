// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal interface IGuardedSuccessorResolver
{
    // Where the instruction goes, given the branches proven so far.
    ImmutableArray<int> Resolve(ImmutableArray<RawCilInstruction> raw, int index, IReadOnlyDictionary<int, int> branches);
}
