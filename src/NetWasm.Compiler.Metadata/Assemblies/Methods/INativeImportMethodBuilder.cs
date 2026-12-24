// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// Builds what a P/Invoke compiles to beside its own method.
internal interface INativeImportMethodBuilder
{
    NativeImportMethods Build(AssemblyDefinitionTables tables, EntityKey declaringType, bool isGeneric, EntityKey key, string name,
        MethodSignatureModel signature);
}
