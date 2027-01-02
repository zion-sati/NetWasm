// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IMethodOrdinalReader
{
    // The type's method behind each ordinal its compiler-generated names use, found by the names each method's body uses.
    IReadOnlyDictionary<int, MethodDefinitionHandle> Read(PEReader image, MetadataReader reader, TypeDefinitionHandle type);
}
