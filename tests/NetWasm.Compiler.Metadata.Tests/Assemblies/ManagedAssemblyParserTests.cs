// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Assemblies.Types;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

public sealed class ManagedAssemblyParserTests
{
    private const string Source = """
        using System.Runtime.InteropServices;
        public struct Flags { public bool A; }
        public interface IThing { }
        public class Thing : IThing { [DllImport("lib")] public static extern int Import(Flags a); public static void Stubbed() { } }
        """;

    [Fact]
    public void AnAssemblyIsItsDefinitionsStubsAndSubstitutions()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var stubbed = assembly.Key(assembly.Method("Stubbed")).MetadataToken;
        ImmutableArray<FeatureSwitchStub> stubs = [new([], true)];

        // A substitution of a method the assembly does not define changes nothing.
        using var parsed = Parse(assembly.Bytes, new() { [stubbed] = stubs, [0x06FFFFFF] = stubs });

        Assert.Equal(stubs, parsed.Methods[stubbed].FeatureSwitchStubs);
        Assert.NotNull(parsed.Methods[assembly.Key(assembly.Method("Import")).MetadataToken].NativeMarshallingStub);
        var thing = assembly.Key(assembly.Type("Thing")).MetadataToken;
        Assert.Equal(HandleKind.TypeReference, parsed.Metadata.BaseTypes[thing].Kind);
        Assert.Equal([(EntityHandle)assembly.Type("IThing")], parsed.Metadata.ImplementedInterfaces[thing]);
        Assert.Equal(("memory/fixture.dll", assembly.Identity), (parsed.Path, parsed.Identity));
    }

    [Fact]
    public void AnAssemblyWithoutRuntimeMarshallingHasNoStubs()
    {
        using var assembly = CompiledAssembly.Of(Source.Replace("public struct Flags", "[assembly: System.Runtime.CompilerServices.DisableRuntimeMarshalling] public struct Flags", StringComparison.Ordinal));

        using var parsed = Parse(assembly.Bytes, []);

        Assert.Null(parsed.Methods[assembly.Key(assembly.Method("Import")).MetadataToken].NativeMarshallingStub);
    }

    [Fact]
    public void AnInvalidImageIsADiagnosticNamingItsPath()
    {
        var failure = Assert.Throws<CompilerException>(() => Parse([1, 2, 3], []));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, failure.Diagnostic.Code);
        Assert.StartsWith("'memory/fixture.dll' is not a valid managed assembly: ", failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAssemblyAnswersForItsResourcesStructsAndCalls()
    {
        using var assembly = CompiledAssembly.Of("""
            public struct Pair { public int A, B; }
            public static unsafe class Calls
            {
                public static int Marshalled(delegate* unmanaged<bool, int> a) => a(true);
                public static int Raw(delegate* unmanaged<int, int> a) => a(1);
            }
            """, resources: [new("data", () => new MemoryStream([1, 2]), isPublic: true)]);
        using var parsed = Parse(assembly.Bytes, []);
        var pair = CliTypeIdentity.Named(assembly.Identity, "", "Pair", true);

        var resource = Assert.Single(parsed.ManifestResources);
        Assert.Equal([1, 2], resource.Data.ToArray());
        Assert.Same(resource, parsed.ManifestResources[0]);
        Assert.Equal(["A", "B"], parsed.DescribeValueType(pair)!.Value.Fields.Select(field => field.Name));
        Assert.Null(parsed.DescribeValueType(CliTypeIdentity.Named(new("Other"), "", "Pair", true)));
        var stubs = Enumerable.Range(1, assembly.Reader.GetTableRowCount(TableIndex.StandAloneSig))
            .Select(row => parsed.FunctionPointerStub(MetadataTokens.GetToken(MetadataTokens.StandaloneSignatureHandle(row)))).OfType<MethodDefinitionModel>();
        Assert.Equal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt), Assert.Single(stubs).Signature.ParameterSignatureTypes[1]);
    }

    // A stub over a P/Invoke is no call's.
    [Fact]
    public void AnImportsStubIsNoFunctionPointers()
    {
        using var assembly = CompiledAssembly.Of(Source);
        using var parsed = Parse(assembly.Bytes, []);
        var import = assembly.Key(assembly.Method("Import")).MetadataToken;

        Assert.True(parsed.Methods.ContainsKey(NativeMarshallingStubSignature.NativeMethodToken(import)));
        Assert.Null(parsed.FunctionPointerStub(import));
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var parser = Parser([]);

        Assert.Throws<ArgumentException>("path", () => parser.Parse(" ", [], AssemblyIdentityAliases.Empty));
        Assert.Throws<ArgumentNullException>("image", () => parser.Parse("a.dll", null!, AssemblyIdentityAliases.Empty));
    }

    private static ManagedAssembly Parse(byte[] image, Dictionary<int, ImmutableArray<FeatureSwitchStub>> substitutions) =>
        Parser(substitutions).Parse("memory/fixture.dll", image, AssemblyIdentityAliases.Empty);

    private static ManagedAssemblyParser Parser(Dictionary<int, ImmutableArray<FeatureSwitchStub>> substitutions) => new(
        new EnumDefinitionValidator(new EnumBaseChecker(), new TypeDefinitionNameReader()),
        new AssemblyDefinitionTableReader(CompiledAssembly.Attributes,
            new NativeVariadicDeclarationReader(NativeImportReaders.Create(), NativeLibraryBinding.All, NoNativeVariadicCalls.Instance, new NativeMarshallingStubPlanner()), StateMachineFinderFactory.CreateKickoffs(), StateMachineFinderFactory.CreateIteratorMembers()),
        AssemblyDefinitionReaderFactory.Create(new ValueTypeDefinitionStackKindResolver(), new NativeCallbackDeclarationReader(),
            NativeLibraryBinding.All, JavaScriptImportBinding.HostInterop),
        new Substitutions(substitutions), new AssemblyStructSourceFactory(),
        new AssemblyStructStubLayer(new NativeStructStubLayer(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner()), new FunctionPointerStubLayer(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner()), Delegates),
        new CrossAssemblyStructStubLayer(new NativeStructStubLayer(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner()), new FunctionPointerStubLayer(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner()), Delegates), new ManifestResourceReader());

    private static readonly DelegateStubLayer Delegates = new(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner(),
        new NativeDelegateDeclarationReader(CompiledAssembly.Attributes, new NativeParameterFactsReader()));

    private sealed class Substitutions(Dictionary<int, ImmutableArray<FeatureSwitchStub>> stubs) : IFeatureSwitchSubstitutionReader
    {
        public Dictionary<int, ImmutableArray<FeatureSwitchStub>> Read(PEReader image, MetadataReader reader) => stubs;
    }
}
