// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

// Reads a literal field's constant as the bits of an integer; null for a constant that is not one.
internal interface ILiteralValueReader
{
    ulong? Read(MetadataReader reader, Constant constant, EntityKey field);
}
