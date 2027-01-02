// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// How a delegate type's native function is called: what a P/Invoke of the delegate's signature would declare.
internal interface INativeDelegateDeclarationReader
{
    NativeImportDeclaration Read(MetadataReader metadata, MethodDefinition invoke, int parameterCount);
}
