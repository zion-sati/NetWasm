// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;

namespace NetWasm.FastEdits.Tests.Outlines;

/// <summary>Two assemblies have the same outline only if they do the same.</summary>
public sealed class AssemblyOutlinerTests : IDisposable
{
    private const string Program = """
        using System; using System.Runtime.CompilerServices;
        [assembly: TypeForwardedTo(typeof(System.Collections.Generic.List<>))]
        public unsafe class CMain
        {
            public event Action First, Second;
            public delegate* unmanaged[SuppressGCTransition]<int> Pointer;
        }
        """;

    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private AssemblyOutline Outline(string source, string resource = "one")
    {
        _folder.Write("a.cs", source);
        _folder.Write("some.txt", "some");
        var emitted = TestFolder.Emit(new GeneratorRunner().Run(_folder.Load(_folder.Arguments("/unsafe+", "/nowarn:CS0067,CS0649,CS0219", $"/resource:some.txt,{resource}", "a.cs"))));
        Assert.True(emitted.Assembly.Length > 0, string.Join('\n', emitted.Diagnostics));
        return new AssemblyOutliner().Outline(emitted.Assembly, emitted.Symbols);
    }

    [Theory]
    [InlineData("Generic.List<>", "Generic.Queue<>")]
    [InlineData("First, Second", "First, Third")]
    [InlineData("SuppressGCTransition", "Cdecl")]
    [InlineData("SuppressGCTransition", "SuppressGCTransition, MemberFunction")]
    public void TellsDefinitionsApart(string old, string now)
    {
        Assert.Contains(old, Program, StringComparison.Ordinal);

        Assert.NotEqual(Outline(Program).Definitions, Outline(Program.Replace(old, now, StringComparison.Ordinal)).Definitions);
    }

    [Fact]
    public void KnowsAResourceByItsName()
    {
        Assert.Equal(Outline(Program).Definitions, Outline(Program).Definitions);
        Assert.NotEqual(Outline(Program).Definitions, Outline(Program, "other").Definitions);
    }

    // Written one after the other, these texts read the same, with quotes and without.
    [Theory]
    [InlineData("""("a", "b\"\n6 ldstr \"c")""", """("a\"\n6 ldstr \"b", "c")""")]
    [InlineData("""("a", "b\n6 ldstr c")""", """("a\n6 ldstr b", "c")""")]
    public void TellsTextsApart(string one, string other) =>
        Assert.NotEqual(Body($"string.Concat{one};"), Body($"string.Concat{other};"));

    // The numbers of these no longer fit in one byte.
    [Fact]
    public void ReadsManyLocals() =>
        Assert.EndsWith("\n2 stloc 2A01\n6 nop \n7 nop \n8 ret \n", Body($"int {string.Join(',', Enumerable.Range(0, 300).Select(static one => $"local{one}"))}; local298 = 1;"), StringComparison.Ordinal);

    // All targets of a switch belong to it.
    [Fact]
    public void ReadsAWideSwitch()
    {
        var body = Body($"switch (new Random().Next()) {{ {string.Concat(Enumerable.Range(0, 100).Select(static one => $"case {one}: Console.Write({one}); break; "))} }}");

        Assert.Equal(2 * 4 * 101, Assert.Single(body.Split('\n'), static line => line.Contains(" switch 64000000", StringComparison.Ordinal)).Split(' ')[2].Length);
    }

    private string Body(string code) => Outline($"using System; public static class CMain {{ public static void Main() {{ {code} }} }}").Methods.Single().Value.Body;

    [Fact]
    public void TellsARequiredModifierFromAnOptionalOne() =>
        Assert.NotEqual(new SignatureNames().GetModifiedType("one", "type", isRequired: true), new SignatureNames().GetModifiedType("one", "type", isRequired: false));

    [Fact]
    public void TellsAClassFromAStruct()
    {
        using var file = new PEReader(Build(static (metadata, library) => metadata.AddTypeReference(library, default, metadata.GetOrAddString("COther"))));
        var (reader, names) = (file.GetMetadataReader(), new SignatureNames());

        Assert.Equal(6, new[] { SignatureTypeKind.Unknown, SignatureTypeKind.Class, SignatureTypeKind.ValueType }.SelectMany(kind => new[]
        {
            names.GetTypeFromDefinition(reader, MetadataTokens.TypeDefinitionHandle(1), (byte)kind), names.GetTypeFromReference(reader, MetadataTokens.TypeReferenceHandle(1), (byte)kind),
        }).Distinct().Count());
    }

    [Fact]
    public void RefusesTwoOfOneName()
    {
        var twice = Build(static (metadata, _) =>
        {
            for (var i = 0; i < 2; i++)
                metadata.AddTypeDefinition(TypeAttributes.Public, default, metadata.GetOrAddString("CTwice"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        });

        Assert.Equal("The assembly defines CTwice twice.", Assert.Throws<BuildNeededException>(() => Outline(twice)).Message);
    }

    [Fact]
    public void RefusesAnAttributeInAnUnknownPlace()
    {
        var marked = Build(static (metadata, library) =>
        {
            var attribute = metadata.AddTypeReference(library, metadata.GetOrAddString("System"), metadata.GetOrAddString("Attribute"));
            var signature = new BlobBuilder();
            new BlobEncoder(signature).MethodSignature(isInstanceMethod: true).Parameters(0, static result => result.Void(), static _ => { });
            metadata.AddCustomAttribute(library, metadata.AddMemberReference(attribute, metadata.GetOrAddString(".ctor"), metadata.GetOrAddBlob(signature)), metadata.GetOrAddBlob(ImmutableArray.Create<byte>(1, 0, 0, 0)));
        });

        Assert.Equal("The assembly has an attribute in an unknown place.", Assert.Throws<BuildNeededException>(() => Outline(marked)).Message);
    }

    [Fact]
    public void NamesATypeOfAnotherModule()
    {
        using var file = new PEReader(Build(static (metadata, _) =>
            metadata.AddTypeReference(metadata.AddModuleReference(metadata.GetOrAddString("other.netmodule")), default, metadata.GetOrAddString("COther"))));

        Assert.Equal("[ModuleReference]COther", new MetadataNames(file.GetMetadataReader()).Name(MetadataTokens.TypeReferenceHandle(1)));
    }

    [Theory]
    [InlineData(HandleKind.ModuleDefinition)]
    [InlineData(HandleKind.Parameter)]
    [InlineData(HandleKind.CustomAttribute)]
    [InlineData(HandleKind.PropertyDefinition)]
    [InlineData(HandleKind.ModuleReference)]
    [InlineData(HandleKind.AssemblyDefinition)]
    [InlineData(HandleKind.GenericParameter)]
    [InlineData(HandleKind.GenericParameterConstraint)]
    public void RefusesWhatHasNoName(HandleKind kind)
    {
        using var file = new PEReader(Build(static (_, _) => { }));
        var names = new MetadataNames(file.GetMetadataReader());

        Assert.Equal($"The assembly names a {kind} where none is expected.", Assert.Throws<BuildNeededException>(() => names.Name(MetadataTokens.EntityHandle((int)kind << 24 | 1))).Message);
    }

    // It has no methods, so any symbols will do.
    private AssemblyOutline Outline(ImmutableArray<byte> assembly)
    {
        _folder.Write("a.cs", "");
        return new AssemblyOutliner().Outline(assembly, TestFolder.Emit(new GeneratorRunner().Run(_folder.Load(_folder.Arguments("a.cs")))).Symbols);
    }

    // An assembly that no C# compiler writes.
    private static ImmutableArray<byte> Build(Action<MetadataBuilder, AssemblyReferenceHandle> add)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("App.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("App"), new Version(1, 0, 0, 0), default, default, default, AssemblyHashAlgorithm.None);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        add(metadata, metadata.AddAssemblyReference(metadata.GetOrAddString("System.Runtime"), new Version(10, 0, 0, 0), default, default, default, default));
        var file = new BlobBuilder();
        new ManagedPEBuilder(PEHeaderBuilder.CreateLibraryHeader(), new MetadataRootBuilder(metadata), new BlobBuilder()).Serialize(file);
        return file.ToImmutableArray();
    }
}
