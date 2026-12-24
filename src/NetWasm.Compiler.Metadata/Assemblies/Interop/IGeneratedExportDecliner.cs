// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Leaves a generated [JSExport] whose shape NetWasm's interop does not take an ordinary method.
internal interface IGeneratedExportDecliner
{
    InteropDeclarations Decline(MetadataReader reader, MethodDefinition method, string methodName, MethodSignatureModel signature,
        InteropDeclarations declarations);
}
