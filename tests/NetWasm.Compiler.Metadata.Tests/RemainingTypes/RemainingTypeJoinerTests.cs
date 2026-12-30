// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.RemainingTypes;
using NetWasm.Compiler.Metadata.Tests.Assemblies;
using NetWasm.Compiler.Metadata.Tests.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests.RemainingTypes;

/// <summary>What a type was is read from the file that still had it, and all else from the edited one.</summary>
public sealed class RemainingTypeJoinerTests : IDisposable
{
    private const string Shared = """
        public abstract class Shape { public abstract int Area(); }
        public interface INamed { int Name(); }
        public interface IHas<T> { T Get(); }
        """;

    private const string Circle = """
        public sealed class Circle : Shape, INamed, IHas<int>
        {
            public static int Made; public Shape Next; private int _r;
            public override int Area() => _r;
            int INamed.Name() => Made;
            int IHas<int>.Get() => _r + 1;
            public sealed class Part : Shape { public override int Area() => 5; }
        }
        """;

    // Its file refers to a member of another instantiation by the number that Circle's has in the older file: the class before it
    // brings the references that come first there.
    private const string Square = """
        public class First { public Shape Next; public Shape Take(Shape shape) => shape; }
        public sealed class Square : Shape, IHas<long>
        {
            public override int Area() => 4;
            long IHas<long>.Get() => 7;
        }
        """;

    private readonly EditedAssembly _app = new(Shared + Circle);
    private readonly OlderAssemblyReader _files = new(new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create(), new NativeCallbackDeclarationReader());
    private readonly RemainingTypeMaterializationFactory _tables = new(new MetadataCompilationMaterializationFactory());

    public void Dispose() => _app.Dispose();

    [Fact]
    public void AProgramWithoutOneIsLeftAsItIs()
    {
        var edited = Snapshot();

        var joined = new RemainingTypeJoiner(new NoFiles()).Join(edited, _app.Inputs);

        Assert.Same(edited, joined);
        Assert.Empty(joined.RemainingTypes);
        Assert.Empty(_tables.Create(joined).OlderSources);
    }

    [Fact]
    public void TheTypeHasWhatItHadAndItsNumbers()
    {
        var (before, joined) = Remove();
        var (circle, part) = (Named(before, "Circle"), Named(before, "Circle+Part"));

        Assert.Equal([circle.Key, part.Key], joined.RemainingTypes.OrderBy(static key => key.MetadataToken));
        Assert.Equal([.. _app.Current.Types.Values.Select(static type => type.Key), circle.Key, part.Key], joined.Types.Select(static type => type.Key));
        Assert.Equal(before.Methods.Values.Where(method => joined.RemainingTypes.Contains(method.DeclaringType)).Select(static method => (method.Key.MetadataToken, method.Name)).Order(),
            joined.Methods.Where(method => joined.RemainingTypes.Contains(method.DeclaringType)).Select(static method => (method.Key.MetadataToken, method.Name)).Order());

        var types = new MetadataTypeRepositoryFactory(_tables).Create(joined);
        var (methods, fields) = (new MetadataMethodRepositoryFactory(_tables).Create(joined), new MetadataFieldRepositoryFactory(_tables).Create(joined));
        Assert.Equal("Circle", types.GetTypeDefinition(circle.Key).Name);
        Assert.Equal(circle.Fields, types.GetTypeDefinition(circle.Key).Fields);
        Assert.All(before.Methods.Values.Where(method => method.DeclaringType == circle.Key), method => Assert.Equal(method.Name, methods.GetMethod(method.Key).Name));
        Assert.All(before.Fields.Values.Where(field => field.DeclaringType == circle.Key), field => Assert.Equal((field.Name, field.SignatureType), (fields.GetField(field.Key).Name, fields.GetField(field.Key).SignatureType)));
        // The edited file's own are its own.
        Assert.All(_app.Current.Methods.Values, method => Assert.Same(method, methods.GetMethod(method.Key)));
        Assert.Same(Named(_app.Current, "Square"), types.GetTypeDefinition(Named(_app.Current, "Square").Key));
    }

    [Fact]
    public void ItsBaseInterfacesAndOverridesAreThoseOfTheOlderFile()
    {
        var (before, joined) = Remove();
        var (circle, square) = (Named(before, "Circle"), Named(_app.Current, "Square"));
        var definitions = new MetadataTypeDefinitionResolverFactory(_tables, new MetadataTypeFinderFactory(_tables));
        var types = new MetadataTypeRepositoryFactory(_tables);
        var identities = new MetadataTypeIdentityResolverFactory(types);
        var shape = Named(before, "Shape");

        Assert.Equal(shape.Key, new MetadataEntityBaseTypeResolverFactory(_tables, definitions).Create(joined).GetBaseType(circle.Key));
        Assert.Equal(shape.Key, new MetadataEntityBaseTypeResolverFactory(_tables, definitions).Create(joined).GetBaseType(square.Key));
        Assert.Equal(CliTypeIdentity.FromDefinition(shape), new MetadataBaseTypeIdentityResolverFactory(_tables, definitions, identities).Create(joined).GetBaseTypeIdentity(CliTypeIdentity.FromDefinition(circle)));
        var interfaces = new MetadataImplementedInterfaceResolverFactory(_tables, definitions, identities).Create(joined);
        Assert.Equal(["[Fixture]IHas`1<primitive:i4>", "[Fixture]INamed"], interfaces.GetInterfaces(CliTypeIdentity.FromDefinition(circle)).Select(static type => type.CanonicalName).Order(StringComparer.Ordinal));
        Assert.Equal(["[Fixture]IHas`1<primitive:i8>"], interfaces.GetInterfaces(CliTypeIdentity.FromDefinition(square)).Select(static type => type.CanonicalName));

        // Both files' references have the same numbers, and one resolver reads both.
        Assert.Equal(DeclaredReference(before), DeclaredReference(_app.Current));
        var overrides = new MetadataMethodImplementationResolverFactory(_tables, definitions, types, new MetadataMethodRepositoryFactory(_tables)).Create(joined);
        Assert.Equal(["[Fixture]IHas`1<primitive:i8>"], Declared(square));
        Assert.Equal(["[Fixture]IHas`1<primitive:i4>", "[Fixture]INamed"], Declared(circle));

        // The one member reference whose parent is an instantiation.
        static int DeclaredReference(ManagedAssembly file) => file.Metadata.Reader.MemberReferences
            .Where(handle => file.Metadata.Reader.GetMemberReference(handle) is { Parent.Kind: HandleKind.TypeSpecification } reference && file.Metadata.Reader.GetString(reference.Name) == "Get")
            .Select(static handle => MetadataTokens.GetToken(handle)).Single();

        string[] Declared(TypeDefinitionModel type) =>
            [.. overrides.GetMethodImplementations(CliTypeIdentity.FromDefinition(type)).Select(static found => found.Declaration.DeclaringType.CanonicalName).Order(StringComparer.Ordinal)];
    }

    // The file that an edit after another one leaves names its definitions by other numbers than the program does.
    [Fact]
    public void AFileOfALaterBuildHasTheProgramsNumbers()
    {
        var circle = Named(_app.Current, "Circle").Key;
        _app.Edit("public class First { public int Made; public int Area() => 9; }" + Shared + Circle);

        var (before, joined) = Remove();

        Assert.Equal(circle, Named(before, "Circle").Key);
        Assert.Contains(circle, joined.RemainingTypes);
        var fields = new MetadataFieldRepositoryFactory(_tables).Create(joined);
        Assert.Equal(["Made", "Next", "_r"], new MetadataTypeRepositoryFactory(_tables).Create(joined).GetTypeDefinition(circle).Fields.Select(field => fields.GetField(field).Name));
    }

    // Found by its assembly and name, as what the program has names it, and by no name alone.
    [Fact]
    public void ItIsFoundWhereItsAssemblyIsNamed()
    {
        var (before, joined) = Remove();
        var circle = Named(before, "Circle");
        var tables = _tables.Create(joined);

        Assert.Same(tables, _tables.Create(joined));
        Assert.Equal(circle.Key, new MetadataTypeDefinitionResolverFactory(_tables, new MetadataTypeFinderFactory(_tables)).Create(joined).ResolveTypeIdentity(CliTypeIdentity.FromDefinition(circle)).Key);
        Assert.DoesNotContain(tables.AllTypes, type => type.Key == circle.Key);
        Assert.Equal(before.Metadata.Reader.GetGuid(before.Metadata.Reader.GetModuleDefinition().Mvid),
            tables.OlderSources[circle.Key].Reader.GetGuid(tables.OlderSources[circle.Key].Reader.GetModuleDefinition().Mvid));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var image = new OlderImage("Fixture", default, [], []);
        Assert.Throws<ArgumentNullException>("files", () => new RemainingTypeJoiner(null!));
        Assert.Throws<ArgumentNullException>("edited", () => new RemainingTypeJoiner(_files).Join(null!, _app.Inputs));
        Assert.Throws<ArgumentNullException>("inputs", () => new RemainingTypeJoiner(_files).Join(Snapshot(), null!));
        Assert.Throws<ArgumentNullException>("edited", () => new RemainingTypeMaterializationFactory(null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => _tables.Create(null!));
        Assert.Throws<ArgumentNullException>("image", () => _files.Read(null!, _app.Current, _app.Inputs));
        Assert.Throws<ArgumentNullException>("edited", () => _files.Read(image, null!, _app.Inputs));
        Assert.Throws<ArgumentNullException>("inputs", () => _files.Read(image, _app.Current, null!));
        Assert.Throws<ArgumentNullException>("stackKinds", () => new OlderAssemblyReader(null!, NativeImportReaders.Create(), new NativeCallbackDeclarationReader()));
        Assert.Throws<ArgumentNullException>("nativeImports", () => new OlderAssemblyReader(new ValueTypeDefinitionStackKindResolver(), null!, new NativeCallbackDeclarationReader()));
        Assert.Throws<ArgumentNullException>("nativeCallbacks", () => new OlderAssemblyReader(new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create(), null!));
    }

    // Circle and what is nested in it go, and Square comes.
    private (ManagedAssembly Before, MetadataCompilationSnapshot Joined) Remove()
    {
        var before = _app.Current;
        _app.Edit(Square + Shared);
        ImmutableArray<int> gone = [Named(before, "Circle").Key.MetadataToken, Named(before, "Circle+Part").Key.MetadataToken];
        var inputs = _app.Inputs with { OlderImages = [new("Fixture", default, before.Bytes, gone)] };
        return (before, new RemainingTypeJoiner(_files).Join(Snapshot(), inputs));
    }

    private MetadataCompilationSnapshot Snapshot() => new([_app.Current], _app.Current.Identity, [.. _app.Current.Types.Values], [.. _app.Current.Methods.Values], []);

    private static TypeDefinitionModel Named(ManagedAssembly assembly, string name) => assembly.Types.Values.Single(type => type.Name == name);

    private sealed class NoFiles : IOlderAssemblyReader
    {
        public ManagedAssembly Read(OlderImage image, ManagedAssembly edited, CompilationInputs inputs) => throw new InvalidOperationException("nothing is gone");
    }
}
