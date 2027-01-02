// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Assemblies;

internal sealed class AssemblyDefinitionTableReader : IAssemblyDefinitionTableReader
{
    private readonly IAttributeFinder _attributes;
    private readonly INativeVariadicDeclarationReader _nativeImports;
    private readonly IStateMachineKickoffFinder _kickoffs;
    private readonly IAsyncIteratorMemberFinder _iterators;

    public AssemblyDefinitionTableReader(
        IAttributeFinder attributes,
        INativeVariadicDeclarationReader nativeImports,
        IStateMachineKickoffFinder kickoffs,
        IAsyncIteratorMemberFinder iterators)
    {
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
        _nativeImports = nativeImports ?? throw new ArgumentNullException(nameof(nativeImports));
        _kickoffs = kickoffs ?? throw new ArgumentNullException(nameof(kickoffs));
        _iterators = iterators ?? throw new ArgumentNullException(nameof(iterators));
    }

    public AssemblyDefinitionTables Read(MetadataReader reader, AssemblyIdentity identity, AssignedDefinitions known,
        AssemblyIdentityAliases aliases)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(known);
        var disablesRuntimeMarshalling = _attributes.Find(reader, reader.GetAssemblyDefinition().GetCustomAttributes(),
            "System.Runtime.CompilerServices.DisableRuntimeMarshallingAttribute") is not null;
        var constants = Enumerable.Range(1, reader.GetTableRowCount(TableIndex.Constant))
            .Select(index => reader.GetConstant(MetadataTokens.ConstantHandle(index)))
            .ToDictionary(constant => known.Tokens.Of(constant.Parent));
        var signatures = SignatureTypeProviderFactory.Create(identity, reader, aliases, names: known.Names);
        var native = _nativeImports.Read(reader, known.Tokens, signatures);
        return new(reader, identity, known.Tokens, known.Names, signatures, constants, native.Imports, native.VariadicCalls, _kickoffs.Find(reader),
            _iterators.Find(reader), disablesRuntimeMarshalling)
        {
            FieldsBesideObjects = known.FieldsBesideObjects,
        };
    }
}
