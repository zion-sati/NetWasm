// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

// An assembly's definitions by token (DefinitionTokens), sized from its tables, so CoreLib's never rehash. When it keeps runtime
// marshalling, CrossAssemblyStructMethods and CrossAssemblyCalliSignatures are the P/Invokes and unmanaged calli signatures
// whose struct positions name a value type of another assembly at any depth, which are laid out once the compilation has read
// every assembly.
internal sealed record AssemblyDefinitions(MetadataReader Reader, AssemblyIdentity Identity, DefinitionTokens Tokens,
    DefinitionNames Names, SignatureTypeProvider Signatures)
{
    public Dictionary<int, TypeDefinitionModel> Types { get; } = new(Reader.TypeDefinitions.Count);
    public Dictionary<int, FieldDefinitionModel> Fields { get; } = new(Reader.FieldDefinitions.Count);
    public Dictionary<int, MethodDefinitionModel> Methods { get; } = new(Reader.MethodDefinitions.Count);
    public Dictionary<int, PropertyDefinitionModel> Properties { get; } = new(Reader.PropertyDefinitions.Count);
    public List<int> CrossAssemblyStructMethods { get; } = [];
    public List<int> CrossAssemblyCalliSignatures { get; } = [];
    // The Invoke methods of delegate types whose native stubs do.
    public List<int> CrossAssemblyDelegates { get; } = [];
}
