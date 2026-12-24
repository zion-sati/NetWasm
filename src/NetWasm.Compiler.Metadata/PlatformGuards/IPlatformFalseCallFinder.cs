// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal interface IPlatformFalseCallFinder
{
    // The calls false on every NetWasm host, by offset, with the arguments each consumes.
    ImmutableDictionary<int, int> Find(MetadataAssemblySnapshot source, byte[] bytes,
        ImmutableArray<RawCilInstruction> raw, ImmutableArray<ExceptionRegion> regions);
}
