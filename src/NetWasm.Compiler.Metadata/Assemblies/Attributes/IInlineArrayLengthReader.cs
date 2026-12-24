// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Attributes;

// Reads the length a type's [InlineArray] declares, 0 without one, and rejects a malformed or repeated one.
internal interface IInlineArrayLengthReader
{
    int Read(MetadataReader reader, TypeDefinition definition, EntityKey type);
}
