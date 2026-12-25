// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Assemblies;

// What an assembly's definitions are read with: its metadata, and what one pass over each table found for all of them.
internal sealed record AssemblyDefinitionTables(
    MetadataReader Reader,
    AssemblyIdentity Identity,
    DefinitionTokens Tokens,
    DefinitionNames Names,
    SignatureTypeProvider Signatures,
    IReadOnlyDictionary<int, Constant> Constants,
    IReadOnlyDictionary<int, NativeImportDeclaration> NativeImports,
    IReadOnlyDictionary<int, NativeVariadicCall> VariadicCalls,
    IReadOnlyDictionary<MethodDefinitionHandle, AsyncStateMachineKickoff> StateMachines,
    IReadOnlyDictionary<MethodDefinitionHandle, AsyncIteratorMember> Iterators,
    bool DisablesRuntimeMarshalling)
{
    // The tokens of the fields an edit added to classes a running program has.
    public FrozenSet<int> FieldsBesideObjects { get; init; } = FrozenSet<int>.Empty;
}
