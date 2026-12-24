// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// Selects the one declaration, of at least one, that gives the program its platform.
internal interface IPlatformDeclarationSelector
{
    PlatformDeclaration Select(ImmutableArray<PlatformDeclaration> declarations, AssemblyIdentity application);
}
