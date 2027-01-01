// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests;

// An assembly's shape is everything but its method bodies: an edit that changes only
// bodies keeps it, and any other change, in any metadata table or its resources, does not.
public sealed class CompilationInputReaderTests
{
    [Fact]
    public void ABuildOfTheSameAssemblyHasItsShape() =>
        Assert.Equal(Shape(Image()), Shape(Image()));

    [Theory]
    [InlineData("module reference")]
    [InlineData("resource")]
    [InlineData("resource data")]
    [InlineData("exported type")]
    [InlineData("file")]
    [InlineData("security")]
    [InlineData("property accessor")]
    [InlineData("event accessor")]
    public void EveryTableAndTheResourcesShapeTheAssembly(string change) =>
        Assert.NotEqual(Shape(Image()), Shape(Image(change)));

    // What an edited body needs that the assembly did not reference before adds a reference and may move the others.
    [Fact]
    public void AReferenceIsNotShape() =>
        Assert.Equal(Shape(Image()), Shape(Image("reference")));

    // But a multidimensional array's method, and the stub of an unmanaged calli, are known by their rows.
    [Theory]
    [InlineData("array method")]
    [InlineData("unmanaged calli")]
    public void AMovedRowThatIsAnIdentityIsShape(string row) =>
        Assert.NotEqual(Shape(Image(row)), Shape(Image(row + " moved")));

    // An unchanged assembly keeps the last compile's detail; one whose bytes differ, or that had none, is read.
    [Fact]
    public void AnUnchangedAssemblysDetailIsCarriedOver()
    {
        var image = Image();
        var first = Read(image, CompilationInputs.Empty);

        Assert.Same(first.Detail, Read(image, new([first])).Detail);
        Assert.Equal(first.Detail!.Shape, Read(image, new([first with { Detail = null }])).Detail!.Shape);
        var changed = Read(Image("file"), new([first]));
        Assert.NotEqual(first.Content, changed.Content);
        Assert.NotEqual(first.Detail.Shape, changed.Detail!.Shape);
    }

    private static InputFingerprint Shape(byte[] image) => Read(image, CompilationInputs.Empty).Detail!.Shape;

    private static AssemblyInputs Read(byte[] image, CompilationInputs previous)
    {
        var assembly = ManagedAssemblyTestFactory.Parse("memory/Shapes.dll", image, AssemblyIdentityAliases.Empty,
            new StackKinds(), new NoNativeImports());
        var snapshot = new MetadataCompilationSnapshot([assembly], assembly.Identity, [], [], []);
        return CompilationInputReaderFactory.Create().Read(snapshot, previous, ImmutableHashSet<string>.Empty).Assemblies.Single();
    }

    private static byte[] Image(string change = "")
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Shapes.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Shapes"), new(1, 0), default, default, 0, 0);
        var runtime = metadata.AddAssemblyReference(metadata.GetOrAddString("System.Runtime"), new(10, 0),
            default, default, 0, default);
        if (change == "reference") metadata.AddTypeReference(runtime, metadata.GetOrAddString("System"), metadata.GetOrAddString("Console"));
        var objectType = metadata.AddTypeReference(runtime, metadata.GetOrAddString("System"), metadata.GetOrAddString("Object"));
        metadata.AddTypeDefinition(TypeAttributes.NotPublic, default, metadata.GetOrAddString("<Module>"), default,
            MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var holder = metadata.AddTypeDefinition(TypeAttributes.Public | TypeAttributes.Abstract,
            metadata.GetOrAddString("Shapes"), metadata.GetOrAddString("Holder"), objectType,
            MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature(isInstanceMethod: true).Parameters(0, returnType => returnType.Void(), _ => { });
        MethodDefinitionHandle Accessor(string name) => metadata.AddMethodDefinition(
            MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual | MethodAttributes.HideBySig,
            MethodImplAttributes.IL, metadata.GetOrAddString(name), metadata.GetOrAddBlob(signature), -1, default);
        var first = Accessor("First");
        var second = Accessor("Second");
        var propertySignature = new BlobBuilder();
        new BlobEncoder(propertySignature).PropertySignature(isInstanceProperty: true)
            .Parameters(0, returnType => returnType.Type().Int32(), _ => { });
        var property = metadata.AddProperty(PropertyAttributes.None, metadata.GetOrAddString("Value"),
            metadata.GetOrAddBlob(propertySignature));
        metadata.AddPropertyMap(holder, property);
        metadata.AddMethodSemantics(property, MethodSemanticsAttributes.Other, change == "property accessor" ? second : first);
        var @event = metadata.AddEvent(EventAttributes.None, metadata.GetOrAddString("Changed"), objectType);
        metadata.AddEventMap(holder, @event);
        metadata.AddMethodSemantics(@event, MethodSemanticsAttributes.Other, change == "event accessor" ? first : second);
        metadata.AddModuleReference(metadata.GetOrAddString(change == "module reference" ? "native_b" : "native_a"));
        metadata.AddManifestResource(ManifestResourceAttributes.Public,
            metadata.GetOrAddString(change == "resource" ? "Shapes.other" : "Shapes.data"), default, 0);
        metadata.AddExportedType(TypeAttributes.Public, metadata.GetOrAddString("System"),
            metadata.GetOrAddString(change == "exported type" ? "Other" : "Forwarded"), runtime, 0);
        metadata.AddAssemblyFile(metadata.GetOrAddString(change == "file" ? "other.netmodule" : "shapes.netmodule"),
            metadata.GetOrAddBlob(new byte[20]), containsMetadata: false);
        metadata.AddDeclarativeSecurityAttribute(EntityHandle.AssemblyDefinition,
            change == "security" ? DeclarativeSecurityAction.RequestOptional : DeclarativeSecurityAction.RequestMinimum,
            metadata.GetOrAddBlob(new byte[] { 0x2E, 0x00 }));
        if (change.StartsWith("array method", StringComparison.Ordinal))
        {
            // int[], then int[,], whose method is known by its row.
            var vector = metadata.AddTypeSpecification(metadata.GetOrAddBlob(new byte[] { 0x1D, 0x08 }));
            var array = metadata.AddTypeSpecification(metadata.GetOrAddBlob(new byte[] { 0x14, 0x08, 0x02, 0x00, 0x00 }));
            var get = metadata.GetOrAddBlob(new byte[] { 0x20, 0x02, 0x08, 0x08, 0x08 });
            if (change.EndsWith("moved", StringComparison.Ordinal)) metadata.AddMemberReference(vector, metadata.GetOrAddString("Moves"), get);
            metadata.AddMemberReference(objectType, metadata.GetOrAddString("ToString"), get);
            metadata.AddMemberReference(array, metadata.GetOrAddString("Get"), get);
        }
        if (change.StartsWith("unmanaged calli", StringComparison.Ordinal))
        {
            // Locals, a managed calli's signature and an unmanaged one's, int (int).
            metadata.AddStandaloneSignature(metadata.GetOrAddBlob(new byte[] { 0x07, 0x01, 0x08 }));
            if (change.EndsWith("moved", StringComparison.Ordinal))
                metadata.AddStandaloneSignature(metadata.GetOrAddBlob(new byte[] { 0x00, 0x01, 0x08, 0x08 }));
            metadata.AddStandaloneSignature(metadata.GetOrAddBlob(new byte[] { 0x01, 0x01, 0x08, 0x08 }));
        }
        var resources = new BlobBuilder();
        byte[] data = change == "resource data" ? [1, 2, 4] : [1, 2, 3];
        resources.WriteInt32(data.Length);
        resources.WriteBytes(data);
        var image = new BlobBuilder();
        new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(metadata), new BlobBuilder(),
            managedResources: resources).Serialize(image);
        return image.ToArray();
    }

    private sealed class StackKinds : IValueTypeDefinitionStackKindResolver
    {
        public CliValueKind Resolve(string canonicalName) => CliValueKind.ValueType;
    }

    private sealed class NoNativeImports : INativeImportDeclarationReader
    {
        public NativeImportDeclaration? Read(MetadataReader metadata, MethodDefinition method) => null;
    }
}

// How a compile's inputs differ from the last compile's, and the form they are kept in.
public sealed class CompilationInputsTests
{
    // An assembly read with detail is shaped by it; one read without, by all its content.
    [Fact]
    public void AnAssemblysShapeIsItsDetailsOrItsContent()
    {
        var detail = new AssemblyInputDetail(new(7, 7), System.Collections.Frozen.FrozenDictionary<int, InputFingerprint>.Empty);

        Assert.Equal(new InputFingerprint(7, 7), new AssemblyInputs("App", new(1, 1), detail).Shape);
        Assert.Equal(new InputFingerprint(1, 1), new AssemblyInputs("App", new(1, 1), null).Shape);
    }

    private static readonly InputFingerprint Shape = new(1, 2);

    private static AssemblyInputs Assembly(string name, ulong content, params (int Token, ulong Body)[] bodies) =>
        new(name, new(content, content), new(Shape,
            bodies.ToDictionary(body => body.Token, body => new InputFingerprint(body.Body, body.Body)).ToFrozenDictionary()));

    [Fact]
    public void KeptInputsReadBackAsTheyWereWritten()
    {
        var inputs = new CompilationInputs([Assembly("App", 1, (0x06000001, 5)), new("Lib", new(2, 2), null)])
        {
            Contributions = new Dictionary<string, MethodContributionRecord>
            {
                ["App::Run"] = new("App", 0x06000001, new(7, 8))
                {
                    FlowSites = [new(0x10, "App::Shape.Area"), new(0x22, "App::Shape.Perimeter")],
                },
                ["App::Helper"] = new("App", 0x06000002, new(9, 10)),
            }.ToFrozenDictionary(StringComparer.Ordinal),
            Items = new InputFingerprint[] { new(ulong.MaxValue, 4), new(3, 4), new(3, ulong.MaxValue) }.ToFrozenSet(),
            Suspensions = new Dictionary<string, ImmutableArray<SuspensionPoint>>
            {
                ["App::Load"] = [new(1, "Call Fetch", "Frame: 0 local 1"), new(2, "Call Store", "Frame: ")],
                ["App::Items"] = [new(-1, "", "")],
            }.ToFrozenDictionary(StringComparer.Ordinal),
        };

        var read = CompilationInputsFormat.Read(CompilationInputsFormat.Write(inputs));

        Assert.Equal(inputs.Assemblies.Select(assembly => (assembly.Name, assembly.Content, assembly.Detail?.Shape)),
            read.Assemblies.Select(assembly => (assembly.Name, assembly.Content, assembly.Detail?.Shape)));
        foreach (var name in new[] { "App::Run", "App::Helper" })
        {
            var (written, kept) = (inputs.Contributions[name], read.Contributions[name]);
            Assert.Equal((written.Assembly, written.Token, written.Fingerprint), (kept.Assembly, kept.Token, kept.Fingerprint));
            Assert.Equal(written.FlowSites, kept.FlowSites);
        }
        Assert.True(inputs.Items.SetEquals(read.Items));
        Assert.Equal(["App::Items", "App::Load"], read.Suspensions.Keys.Order(StringComparer.Ordinal));
        Assert.All(inputs.Suspensions, method => Assert.Equal(method.Value, read.Suspensions[method.Key]));
    }

    [Fact]
    public void KeptDefinitionsReadBackAsTheyWereWritten()
    {
        var definitions = new Dictionary<DefinitionIdentity, KeptDefinition>
        {
            [new(new(1, 2), 0)] = new(0x06000001, "Run", new(3, 4)) { Annotations = new(5, 6), Owner = 0x02000002 },
            [new(new(1, 2), 1)] = new(0x06000007, "<Run>b__4_0", new(7, 8)) { IsVirtual = true },
            [new(new(1, 2), 2)] = new(0x04000003, "Old", new(9, 8)) { IsBesideObject = true, IsGone = true },
        };
        var app = Assembly("App", 1, (0x06000001, 5));
        var inputs = new CompilationInputs([app with { Detail = app.Detail! with { Definitions = definitions.ToFrozenDictionary(), ModuleShape = new(9, 9), HasExtensions = true } }]);

        var read = Assert.Single(CompilationInputsFormat.Read(CompilationInputsFormat.Write(inputs)).Assemblies).Detail!;

        Assert.Equal((new(9, 9), true), (read.ModuleShape, read.HasExtensions));
        Assert.Equal(definitions.OrderBy(static definition => definition.Key.Alike), read.Definitions.OrderBy(static definition => definition.Key.Alike));
    }

    // Bodies are written by token and contributions by assembly, token and name, whatever order their maps enumerate in, so the same inputs
    // write the same bytes from one compile to the next.
    [Fact]
    public void TheSameInputsWriteTheSameBytes()
    {
        string[] names = ["App::Run", "App::Helper", "App::Main", "App::Load", "Lib::Area", "Lib::Perimeter", "App::Shape..ctor"];
        static MethodContributionRecord Contribution(string name) =>
            new(name[..3], name.Length, new((ulong)name.Length, 1)) { FlowSites = [new(name.Length, name)] };
        static CompilationInputs Inputs(IEnumerable<string> names, IEnumerable<int> tokens) =>
            new([Assembly("App", 1, [.. tokens.Select(token => (token, (ulong)token))])])
            {
                Contributions = names.ToDictionary(name => name, Contribution).ToFrozenDictionary(StringComparer.Ordinal),
                Items = tokens.Select(token => new InputFingerprint((ulong)token / 3, (ulong)token)).ToFrozenSet(),
                Suspensions = names.ToDictionary(name => name, name => ImmutableArray.Create(new SuspensionPoint(1, name, "")))
                    .ToFrozenDictionary(StringComparer.Ordinal),
            };
        var forward = Inputs(names, Enumerable.Range(0x06000001, 12));
        var backward = Inputs(names.Reverse(), Enumerable.Range(0x06000001, 12).Reverse());

        Assert.NotEqual(forward.Contributions.Keys, backward.Contributions.Keys);
        Assert.NotEqual(forward.Assemblies[0].Detail!.Bodies.Keys, backward.Assemblies[0].Detail!.Bodies.Keys);
        Assert.Equal(CompilationInputsFormat.Write(forward), CompilationInputsFormat.Write(backward));
    }

    // Inputs kept by another version, or damaged, read as none: the next compile reads all.
    [Theory]
    [InlineData("short")]
    [InlineData("magic")]
    [InlineData("version")]
    [InlineData("assemblies")]
    [InlineData("bodies")]
    [InlineData("definitions")]
    [InlineData("contributions")]
    [InlineData("sites")]
    [InlineData("items")]
    [InlineData("waiting")]
    [InlineData("places")]
    [InlineData("truncated")]
    public void InputsThatAreNotTheseReadAsNone(string damage)
    {
        var bytes = CompilationInputsFormat.Write(new([Assembly("App", 1, (0x06000001, 5))])
        {
            Contributions = new Dictionary<string, MethodContributionRecord> { ["A"] = new("A", 1, new(1, 1)) }
                .ToFrozenDictionary(StringComparer.Ordinal),
            Suspensions = new Dictionary<string, ImmutableArray<SuspensionPoint>> { ["A"] = [new(1, "", "")] }.ToFrozenDictionary(StringComparer.Ordinal),
        });
        // Magic, version and count; the name "App" (length-prefixed), content (16), detail flag,
        // shape (16), then the body count.
        var bodies = 12 + 4 + 16 + 1 + 16;
        // Their count (4), the name "A" (2), its place count (4), and the place: its state (4) and two empty texts.
        // The count of older files (4) is last.
        const int Waiting = 4 + 2 + 4 + 4 + 1 + 1 + 4;
        bytes = damage switch
        {
            "short" => bytes[..8],
            "magic" => Patched(bytes, 0, 0),
            "version" => Patched(bytes, 4, 99),
            "assemblies" => Patched(bytes, 8, -1),
            "bodies" => Patched(bytes, bodies, -1),
            // After the body count, the one body's token (4) and fingerprint (16), and the module's shape (16).
            "definitions" => Patched(bytes, bodies + 4 + 4 + 16 + 16, -1),
            // The contribution count, before the one contribution: its name "A" and assembly "A" (2 bytes each),
            // token (4), fingerprint (16) and site count (4), the item count (4) and the methods that wait.
            "contributions" => Patched(bytes, bytes.Length - Waiting - 4 - 2 - 2 - 4 - 16 - 4 - 4, -1),
            // The site count of that contribution.
            "sites" => Patched(bytes, bytes.Length - Waiting - 8, -1),
            "items" => Patched(bytes, bytes.Length - Waiting - 4, -1),
            "waiting" => Patched(bytes, bytes.Length - Waiting, -1),
            "places" => Patched(bytes, bytes.Length - Waiting + 4 + 2, -1),
            _ => bytes[..^5],
        };

        Assert.Empty(CompilationInputsFormat.Read(bytes).Assemblies);
    }

    private static readonly byte[] OldDll = [.. Enumerable.Range(0, 300).Select(static value => (byte)value)];

    private static CompilationInputs WithOlderImage() => new([Assembly("App", 1, (0x06000001, 5))])
    {
        OlderImages = [new("App", ContentFingerprint.Of(OldDll), [.. OldDll], [0x02000004, 0x02000009])],
    };

    [Fact]
    public void AnOlderFileReadsBackWithTheTypesItIsKeptFor()
    {
        var read = Assert.Single(CompilationInputsFormat.Read(CompilationInputsFormat.Write(WithOlderImage())).OlderImages);

        Assert.Equal(("App", ContentFingerprint.Of(OldDll)), (read.Assembly, read.Content));
        Assert.Equal(OldDll, read.Bytes);
        Assert.Equal([0x02000004, 0x02000009], read.Types);
    }

    // The place for them is their count, and nothing else.
    [Fact]
    public void InputsWithoutAnOlderFileHaveOnlyTheirCount()
    {
        var with = CompilationInputsFormat.Write(WithOlderImage());
        var without = CompilationInputsFormat.Write(WithOlderImage() with { OlderImages = [] });

        // The name, the fingerprint, the types and the bytes, each with its length.
        Assert.Equal(4 + 16 + 4 + 2 * 4 + 4 + OldDll.Length, with.Length - without.Length);
        Assert.Equal([0, 0, 0, 0], without[^4..]);
    }

    // The definitions say what is gone, and only the right file says what it was, so without it nothing of the inputs is used.
    [Theory]
    [InlineData("missing")]
    [InlineData("cut off")]
    [InlineData("of another build")]
    [InlineData("images")]
    [InlineData("types")]
    [InlineData("length")]
    [InlineData("longer than the file")]
    public void InputsWhoseOlderFileIsNotTheOneReadAsNone(string damage)
    {
        var bytes = CompilationInputsFormat.Write(WithOlderImage());
        var image = bytes.Length - OldDll.Length;
        bytes = damage switch
        {
            "missing" => bytes[..image],
            "cut off" => bytes[..^1],
            "of another build" => [.. bytes[..image], .. OldDll.Reverse()],
            "images" => Patched(bytes, image - 4 - 2 * 4 - 4 - 16 - 4 - 4, -1),
            "types" => Patched(bytes, image - 4 - 2 * 4 - 4, -1),
            "length" => Patched(bytes, image - 4, -1),
            _ => Patched(bytes, image - 4, OldDll.Length + 1),
        };

        var read = CompilationInputsFormat.Read(bytes);

        Assert.Empty(read.Assemblies);
        Assert.Empty(read.OlderImages);
    }

    private static byte[] Patched(byte[] bytes, int at, int value)
    {
        var copy = bytes.ToArray();
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(at), value);
        return copy;
    }
}
