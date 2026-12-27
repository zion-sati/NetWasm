// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal interface IMethodLookupReferenceReader
{
    // The tokens an assembly calls Type.GetMethod with, which looks a type's methods up by name; empty where it does not.
    ImmutableHashSet<int> Read(MetadataReader assembly);
}
