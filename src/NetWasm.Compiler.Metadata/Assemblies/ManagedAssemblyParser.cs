// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Assemblies.Types;

namespace NetWasm.Compiler.Metadata.Assemblies;

internal sealed class ManagedAssemblyParser : IManagedAssemblyParser
{
    private readonly IEnumDefinitionValidator _enums;
    private readonly IDefinitionAssigner _assigner;
    private readonly IAssemblyDefinitionTableReader _tables;
    private readonly IAssemblyDefinitionReader _definitions;
    private readonly IFeatureSwitchSubstitutionReader _substitutions;
    private readonly IAssemblyStructSourceFactory _structs;
    private readonly IAssemblyStructStubLayer _structStubs;
    private readonly ICrossAssemblyStructStubLayer _crossAssemblyStubs;
    private readonly IManifestResourceReader _resources;

    public ManagedAssemblyParser(
        IEnumDefinitionValidator enums,
        IDefinitionAssigner assigner,
        IAssemblyDefinitionTableReader tables,
        IAssemblyDefinitionReader definitions,
        IFeatureSwitchSubstitutionReader substitutions,
        IAssemblyStructSourceFactory structs,
        IAssemblyStructStubLayer structStubs,
        ICrossAssemblyStructStubLayer crossAssemblyStubs,
        IManifestResourceReader resources)
    {
        _enums = enums ?? throw new ArgumentNullException(nameof(enums));
        _assigner = assigner ?? throw new ArgumentNullException(nameof(assigner));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _substitutions = substitutions ?? throw new ArgumentNullException(nameof(substitutions));
        _structs = structs ?? throw new ArgumentNullException(nameof(structs));
        _structStubs = structStubs ?? throw new ArgumentNullException(nameof(structStubs));
        _crossAssemblyStubs = crossAssemblyStubs ?? throw new ArgumentNullException(nameof(crossAssemblyStubs));
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
    }

    public ManagedAssembly Parse(string path, byte[] image, AssemblyIdentityAliases assemblyIdentityAliases)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(image);
        try
        {
            // Over the image itself, so concurrent method body reads take no lock.
            var peReader = new PEReader(ImmutableCollectionsMarshal.AsImmutableArray(image));
            var reader = peReader.GetMetadataReader();
            var identity = new AssemblyIdentity(reader.GetString(reader.GetAssemblyDefinition().Name));
            _enums.Validate(reader, path);
            var tables = _tables.Read(reader, identity, _assigner.Assign(identity, peReader, reader), assemblyIdentityAliases);
            var definitions = _definitions.Read(peReader, tables);
            // A struct's native layout is its own, whatever assembly declares it, so another assembly may ask for it.
            var structs = _structs.Create(definitions);
            _structStubs.Lay(definitions, structs, tables.DisablesRuntimeMarshalling);
            foreach (var (imageToken, stubs) in _substitutions.Read(peReader, reader))
            {
                var token = definitions.Tokens.OfImage(imageToken);
                if (definitions.Methods.TryGetValue(token, out var method))
                    definitions.Methods[token] = method with { FeatureSwitchStubs = stubs };
            }
            return new ManagedAssembly(path, image, peReader, definitions, Snapshot(definitions, assemblyIdentityAliases), structs,
                _crossAssemblyStubs, _resources);
        }
        catch (BadImageFormatException exception)
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata,
                $"'{path}' is not a valid managed assembly: {exception.Message}"));
        }
    }

    private static MetadataAssemblySnapshot Snapshot(AssemblyDefinitions definitions, AssemblyIdentityAliases aliases)
    {
        var reader = definitions.Reader;
        TypeDefinition Definition(int token) => reader.GetTypeDefinition((TypeDefinitionHandle)definitions.Tokens.Handle(token));
        return new(definitions.Identity, reader, definitions.Types, definitions.Fields, definitions.Methods,
            definitions.Types.Keys.ToDictionary(token => token, token => Definition(token).BaseType),
            definitions.Types.Keys.ToDictionary(token => token, token => Definition(token).GetInterfaceImplementations()
                .Select(handle => reader.GetInterfaceImplementation(handle).Interface).ToImmutableArray()))
        {
            AssemblyIdentityAliases = aliases,
            Tokens = definitions.Tokens,
            Names = definitions.Names,
            Properties = definitions.Properties,
        };
    }
}
