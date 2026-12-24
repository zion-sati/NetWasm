// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Gives each imported method a name made of what it imports, unique in the program.
public interface IJavaScriptImportNamer
{
    ImmutableDictionary<EntityKey, string> Name(ImmutableArray<MethodDefinitionModel> methods);
}
