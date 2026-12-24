// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Reads which parameters, and whether the result, are annotated not null; an oblivious annotation counts as nullable.
internal interface INonNullableReader
{
    (ImmutableArray<bool> Parameters, bool Result) Read(MetadataReader reader, MethodDefinition method, int count);
}
