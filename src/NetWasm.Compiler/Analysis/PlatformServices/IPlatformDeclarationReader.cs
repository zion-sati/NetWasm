// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// Reads the platforms the program's assemblies declare, in assembly order.
internal interface IPlatformDeclarationReader
{
    ImmutableArray<PlatformDeclaration> Read(MetadataCompilationSnapshot metadata);
}
