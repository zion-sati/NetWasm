// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class SidecarPlanner(
    IRuntimeTypeSymbolTableBuilder typeSymbols,
    ITypeIdentityResolverFactory typeIdentities,
    IAssemblyIdentityFormatterFactory assemblyNames,
    IRuntimeTypeAssemblyResolverFactory assemblyResolvers,
    IStaticFieldLayoutProviderFactory staticFields,
    IUnnamedTypeFinder unnamedTypes) : ISidecarPlanner
{
    private readonly IRuntimeTypeSymbolTableBuilder _typeSymbols =
        typeSymbols ?? throw new ArgumentNullException(nameof(typeSymbols));
    private readonly ITypeIdentityResolverFactory _typeIdentities =
        typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly IAssemblyIdentityFormatterFactory _assemblyNames =
        assemblyNames ?? throw new ArgumentNullException(nameof(assemblyNames));
    private readonly IRuntimeTypeAssemblyResolverFactory _assemblyResolvers =
        assemblyResolvers ?? throw new ArgumentNullException(nameof(assemblyResolvers));
    private readonly IStaticFieldLayoutProviderFactory _staticFields =
        staticFields ?? throw new ArgumentNullException(nameof(staticFields));
    private readonly IUnnamedTypeFinder _unnamedTypes =
        unnamedTypes ?? throw new ArgumentNullException(nameof(unnamedTypes));

    public PlannedSidecars Plan(MetadataCompilationSnapshot metadata, ProgramMetadataServices services, ReachableProgram program,
        ManagedLayoutSnapshot layouts, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(options);
        var names = _typeSymbols.Build(layouts, _typeIdentities.Create(metadata), services.TypeDefinitions,
            layouts.StaticData.RuntimeAssemblies, _assemblyNames.Create(metadata.Assemblies),
            _assemblyResolvers.Create(services.TypeDefinitions), layouts.TypeCapacity);
        var loadsNames = options.EmitTypeNames && ReachesTypeSymbolsLoader(program, services.Types, services.Methods);
        // An edit of a hot-reload build can make a Type object the program could not, and the running program holds the first
        // compile's names.
        if (loadsNames && options.HotReloadAssemblies.IsEmpty)
        {
            var unnamed = _unnamedTypes.Find(metadata, program, layouts);
            if (!unnamed.IsEmpty)
                names = names with { UnnamedTypeIds = unnamed, Digest = Digest(names.Digest, unnamed) };
        }
        return new(new WasmSidecarRequest(
            options.ProgramFileName,
            loadsNames,
            names.Digest,
            SidecarDescriptorSlot(program, services.Types, services.Fields, _staticFields.Create(layouts))), names);
    }

    // The digest goes into the build ID by which a program takes its file, so it covers which names the file leaves out: another
    // build's file, with the same types but without a name this program reads, is not this one's.
    private static ImmutableArray<byte> Digest(ImmutableArray<byte> names, ImmutableHashSet<int> unnamed)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(names.AsSpan());
        var number = new byte[sizeof(int)];
        foreach (var typeId in unnamed.Order())
        {
            BinaryPrimitives.WriteInt32LittleEndian(number, typeId);
            hash.AppendData(number);
        }
        return [.. hash.GetHashAndReset()];
    }

    // CoreLib's ProgramSidecars.LoadTypeSymbols, which the name readers call: a program reaches it only when
    // something reads a type name.
    private static bool ReachesTypeSymbolsLoader(ReachableProgram program, ITypeRepository types, IMethodRepository methods)
    {
        foreach (var key in program.Methods.Keys)
        {
            var method = methods.GetMethod(key);
            if (method.Name != "LoadTypeSymbols")
                continue;
            var type = types.GetTypeDefinition(method.DeclaringType);
            if (type.Namespace == "System.Runtime.InteropServices" && type.Name == "ProgramSidecars")
                return true;
        }
        return false;
    }

    // CoreLib's ProgramSidecars.s_descriptor, the word the runtime initializer fills with the sidecar
    // descriptor's address; null when nothing reachable reads it.
    private static int? SidecarDescriptorSlot(
        ReachableProgram program,
        ITypeRepository types,
        IFieldRepository fields,
        IStaticFieldLayoutProvider staticFields)
    {
        foreach (var key in program.Fields)
        {
            var field = fields.GetField(key);
            if (!field.IsStatic || field.Name != "s_descriptor")
                continue;
            var type = types.GetTypeDefinition(field.DeclaringType);
            if (type.Namespace == "System.Runtime.InteropServices" && type.Name == "ProgramSidecars")
                return staticFields.GetStaticFieldLayout(key).Address.Value;
        }
        return null;
    }
}
