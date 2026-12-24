// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Gives each imported method the name its import has in the WebAssembly module, unique within the import's module and
// other than the imports the host supplies unchanged ([WasmImportLinkage]).
public interface IJavaScriptImportLinkNamer
{
    ImmutableDictionary<EntityKey, string> Name(ImmutableArray<MethodDefinitionModel> methods, IEnumerable<HostImportIdentity> unchanged);
}
