// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.NativeStubs;

// Reads an assembly's P/Invokes and which of them are declarations of a C variadic function.
internal interface INativeVariadicDeclarationReader
{
    NativeImportDeclarations Read(MetadataReader reader, DefinitionTokens tokens, SignatureTypeProvider signatures);
}
