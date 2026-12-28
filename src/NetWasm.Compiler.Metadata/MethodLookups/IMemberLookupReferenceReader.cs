// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal interface IMemberLookupReferenceReader
{
    // The tokens an assembly calls the System.Type method of the name with, which looks a type's members up; empty where it does not.
    ImmutableHashSet<int> Read(MetadataReader assembly, string operation);
}
