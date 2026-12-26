// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// Reads whether a method compiles as runtime async.
internal interface IRuntimeAsyncDeclarationReader
{
    // `returned` is the type the method returns.
    RuntimeAsyncDeclaration Read(AssemblyDefinitionTables tables, bool declaresValueType, MethodDefinitionHandle handle,
        CliTypeIdentity returned);
}
