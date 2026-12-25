// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.Assemblies;
using AssemblyIdentity = NetWasm.Compiler.Core.AssemblyIdentity;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

// A C# source compiled over the running framework's core library, with the actors that read an assembly's definitions.
internal sealed class CompiledAssembly : IDisposable
{
    internal static readonly AttributeTypeNameReader Names = new(new TypeDefinitionNameReader());
    internal static readonly AttributeFinder Attributes = new(Names);

    private CompiledAssembly(byte[] bytes)
    {
        Bytes = bytes;
        Image = new PEReader(ImmutableArray.Create(bytes));
        Reader = Image.GetMetadataReader();
        Identity = new(Reader.GetString(Reader.GetAssemblyDefinition().Name));
        Signatures = SignatureTypeProviderFactory.Create(Identity, Reader);
    }

    internal byte[] Bytes { get; }
    internal PEReader Image { get; }
    internal MetadataReader Reader { get; }
    internal AssemblyIdentity Identity { get; }
    internal SignatureTypeProvider Signatures { get; }

    internal static CompiledAssembly Of(string source, string name = "Fixture", IEnumerable<ResourceDescription>? resources = null)
    {
        var compilation = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true,
                optimizationLevel: OptimizationLevel.Release, nullableContextOptions: NullableContextOptions.Enable));
        using var output = new MemoryStream();
        var result = compilation.Emit(output, manifestResources: resources);
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        return new(output.ToArray());
    }

    internal TypeDefinitionHandle Type(string name) => Reader.TypeDefinitions
        .Single(handle => Reader.GetString(Reader.GetTypeDefinition(handle).Name) == name);

    internal MethodDefinitionHandle Method(string name) => Reader.MethodDefinitions
        .Single(handle => Reader.GetString(Reader.GetMethodDefinition(handle).Name) == name);

    internal FieldDefinitionHandle Field(string name) => Reader.FieldDefinitions
        .Single(handle => Reader.GetString(Reader.GetFieldDefinition(handle).Name) == name);

    internal EntityKey Key(EntityHandle handle) => new(Identity, MetadataTokens.GetToken(handle));

    internal MethodSignatureModel Signature(MethodDefinitionHandle handle)
    {
        var decoded = Reader.GetMethodDefinition(handle).DecodeSignature(Signatures, null);
        return new(decoded.ReturnType, decoded.ParameterTypes);
    }

    internal AssemblyDefinitionTables Tables(INativeImportBinder? binder = null, INativeVariadicCallPlanner? variadics = null,
        AssignedDefinitions? known = null) =>
        new AssemblyDefinitionTableReader(Attributes,
            new NativeVariadicDeclarationReader(NativeImportReaders.Create(), binder ?? NativeLibraryBinding.All, variadics ?? NoNativeVariadicCalls.Instance, new NativeMarshallingStubPlanner()), StateMachineFinderFactory.CreateKickoffs(), StateMachineFinderFactory.CreateIteratorMembers()).Read(Reader, Identity,
                known ?? AssignedDefinitions.Image, AssemblyIdentityAliases.Empty);

    // The definitions before their struct stubs are laid out.
    internal AssemblyDefinitions Definitions(INativeImportBinder? binder = null, JavaScriptImportBinding? host = null) =>
        AssemblyDefinitionReaderFactory.Create(new ValueTypeDefinitionStackKindResolver(), new NativeCallbackDeclarationReader(),
            binder ?? NativeLibraryBinding.All, host ?? JavaScriptImportBinding.HostInterop).Read(Image, Tables(binder));

    internal ManagedAssembly Parse(JavaScriptImportBinding? host = null, INativeImportBinder? binder = null,
        IDefinitionAssigner? definitions = null) =>
        ManagedAssemblyTestFactory.Parse("memory/fixture.dll", Bytes, AssemblyIdentityAliases.Empty,
            new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create(), nativeBinding: binder, javaScriptBinding: host, definitions: definitions);

    public void Dispose() => Image.Dispose();
}
