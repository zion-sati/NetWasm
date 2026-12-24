// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Reads the names of a method's parameters, empty for one without a name.
internal interface IParameterNameReader
{
    ImmutableArray<string> Read(MetadataReader reader, MethodDefinition method, int count);
}
