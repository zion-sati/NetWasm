// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Decides what the program's host makes of a method's [JSImport].
internal interface IJavaScriptImportBinder
{
    InteropDeclarations Bind(InteropDeclarations declarations, bool hasBody, MethodSignatureModel signature);
}
