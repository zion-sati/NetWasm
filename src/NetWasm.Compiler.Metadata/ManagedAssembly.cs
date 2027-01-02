// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;

namespace NetWasm.Compiler.Metadata;

// An assembly as it was read (ManagedAssemblyParser), over its image, which it holds until it is disposed.
public sealed class ManagedAssembly : IDisposable
{
    private readonly PEReader _peReader;
    private readonly byte[] _image;
    private readonly AssemblyDefinitions _definitions;
    private readonly MetadataAssemblySnapshot _metadata;
    // This assembly's value types, as runtime marshalling lays them out natively.
    private readonly IAssemblyStructSource _structs;
    private readonly ICrossAssemblyStructStubLayer _structStubs;
    private readonly IManifestResourceReader _resources;
    private readonly bool _isLent;
    private ImmutableArray<ManifestResourceData> _manifestResources;
    private bool _disposed;

    internal ManagedAssembly(string path, byte[] image, PEReader peReader, AssemblyDefinitions definitions,
        MetadataAssemblySnapshot metadata, IAssemblyStructSource structs, ICrossAssemblyStructStubLayer structStubs,
        IManifestResourceReader resources, bool isLent = false)
    {
        _isLent = isLent;
        Path = path ?? throw new ArgumentNullException(nameof(path));
        _image = image ?? throw new ArgumentNullException(nameof(image));
        _peReader = peReader ?? throw new ArgumentNullException(nameof(peReader));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        _structs = structs ?? throw new ArgumentNullException(nameof(structs));
        _structStubs = structStubs ?? throw new ArgumentNullException(nameof(structStubs));
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        Culture = Reader.GetString(Reader.GetAssemblyDefinition().Culture);
        References = [.. Reader.AssemblyReferences
            .Select(handle => Reader.GetString(Reader.GetAssemblyReference(handle).Name))
            .Order(StringComparer.Ordinal)];
    }

    public AssemblyIdentity Identity => _definitions.Identity;

    // The assembly's culture: empty for a neutral assembly; a satellite resource assembly names the culture its
    // resources are for (cs-CZ/App.resources.dll).
    public string Culture { get; }
    public string Path { get; }
    public MetadataReader Reader => _definitions.Reader;
    public ImmutableArray<string> References { get; }
    public IReadOnlyDictionary<int, TypeDefinitionModel> Types => _definitions.Types;
    public IReadOnlyDictionary<int, FieldDefinitionModel> Fields => _definitions.Fields;
    public IReadOnlyDictionary<int, MethodDefinitionModel> Methods => _definitions.Methods;
    public IReadOnlyDictionary<int, PropertyDefinitionModel> Properties => _definitions.Properties;
    internal MetadataAssemblySnapshot Metadata => _metadata;
    internal DefinitionTokens Tokens => _definitions.Tokens;
    internal DefinitionNames Names => _definitions.Names;
    // The assembly file's bytes, as loaded.
    internal ReadOnlySpan<byte> Image => _image;
    internal ImmutableArray<byte> Bytes => ImmutableCollectionsMarshal.AsImmutableArray(_image);
    internal PEReader PortableExecutableReader
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _peReader;
        }
    }

    // The resources embedded in the image. Read only when a program needs them.
    public ImmutableArray<ManifestResourceData> ManifestResources
    {
        get
        {
            if (_manifestResources.IsDefault) _manifestResources = _resources.Read(_peReader, Reader);
            return _manifestResources;
        }
    }

    // Whether its native stubs are laid with structs of other assemblies, so that it is not the same beside another version of one.
    internal bool HasStructsOfOthers =>
        _definitions.CrossAssemblyStructMethods.Count != 0 || _definitions.CrossAssemblyCalliSignatures.Count != 0 || _definitions.CrossAssemblyDelegates.Count != 0;

    // The same assembly for one compilation, which disposes what it was given and leaves this one as it is.
    internal ManagedAssembly Lend() => new(Path, _image, _peReader, _definitions, _metadata, _structs, _structStubs, _resources, isLent: true);

    public void Dispose()
    {
        if (_disposed) return;
        if (!_isLent) _peReader.Dispose();
        _disposed = true;
    }

    // Lays out the P/Invokes and unmanaged calli signatures whose structs reach into other assemblies, as desktop .NET
    // lays out a struct of any assembly, once the compilation has read every assembly. Before the compilation's
    // snapshot is taken; an assembly whose signatures name only its own structs has nothing to do.
    internal void LayCrossAssemblyStructStubs(INativeStructSource compilation) => _structStubs.Lay(_definitions, compilation);

    // One of this assembly's value types and its instance fields, for a compilation that lays out another assembly's
    // struct; null when this assembly does not declare it.
    internal (TypeDefinitionModel Definition, ImmutableArray<FieldDefinitionModel> Fields)? DescribeValueType(CliTypeIdentity type) =>
        _structs.Describe(type);

    // The stub an unmanaged calli of this standalone signature calls instead, when its signature takes runtime
    // marshalling (FunctionPointerStubLayer).
    internal MethodDefinitionModel? FunctionPointerStub(int signatureToken) =>
        _definitions.Methods.TryGetValue(NativeMarshallingStubSignature.NativeMethodToken(signatureToken), out var stub) &&
        stub.NativeMarshallingStub is { FunctionPointer: not null } ? stub : null;
}
