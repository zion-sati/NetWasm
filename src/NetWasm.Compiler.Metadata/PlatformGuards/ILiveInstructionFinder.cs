// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal interface ILiveInstructionFinder
{
    // The offsets the method's entry reaches, or null when a target is not an instruction.
    ImmutableHashSet<int>? Find(ImmutableArray<RawCilInstruction> raw, ImmutableArray<ExceptionRegion> regions,
        IReadOnlyDictionary<int, int> branches);
}
