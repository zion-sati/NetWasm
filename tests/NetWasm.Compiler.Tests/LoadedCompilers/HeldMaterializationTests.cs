// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Validation;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

// What a loaded compiler makes and validates again after an edit, against what a new one makes of the same assemblies.
public sealed class HeldMaterializationTests : IDisposable
{
    private const string App = "namespace App; public class Page { public int Count; public int Size { get; set; } public int Show() => Count; } public class Old; public class Shared;";

    private readonly TestAssets _assets = TestAssets.Create();
    private readonly List<ManagedAssembly> _read = [];
    private readonly ManagedAssemblyLoader _loader = new(
        new ManagedAssemblyImageReader(),
        new ValueTypeDefinitionStackKindResolver(),
        new NativeImportDeclarationReader(new NativeParameterFactsReader(), new NativeImportAttributeReader()),
        new NativeCallbackDeclarationReader());
    private readonly HeldAssemblies _first = new();
    private readonly CompilerInvariantExceptionFactory _exceptions = new();

    public void Dispose()
    {
        foreach (var assembly in _read) assembly.Dispose();
        _assets.Dispose();
    }

    // An edit that adds, changes and removes types and members; one that removes an assembly; one that adds another; and one that
    // gives an assembly's type to another.
    [Theory]
    [InlineData("nothing")]
    [InlineData("edited")]
    [InlineData("removed")]
    [InlineData("added")]
    [InlineData("moved")]
    public void AnEditsTablesAreThoseOfANewCompiler(string edit)
    {
        var (app, one, two) = (Read("App", App), Read("One", "namespace Both; public class Shared; public class First;"), Read("Two", "namespace Both; public class Shared;"));
        var before = Snapshot(app, one, two);
        var held = new HeldMaterializationFactory(new MetadataCompilationMaterializationFactory(), new MaterializationRenewer(), new(), _first);
        var whole = held.Create(before);
        Assert.Same(whole, _first.Whole);

        var now = edit switch
        {
            "nothing" => before with { },
            "edited" => Snapshot(Read("App", "namespace App; public class New { public string Text; } public class Page { public long Count; public int Show() => 1; public int Hide() => 2; } public class Shared;"), one, two),
            "removed" => Snapshot(app, two),
            "added" => Snapshot(app, one, Read("Three", "namespace Both; public class Shared; public class Third;"), two),
            _ => Snapshot(app, Read("One", "namespace Both; public class Shared;"), Read("Two", "namespace Both; public class First; public class Shared;")),
        };
        var next = new HeldAssemblies();
        var made = new HeldMaterializationFactory(new None(), new MaterializationRenewer(), _first, next);
        var tables = made.Create(now);

        AssertSame(new MetadataCompilationMaterializationFactory().Create(now), tables, [.. before.Assemblies, .. now.Assemblies]);
        Assert.Same(tables, made.Create(now));
        // The edit after it starts from the same tables, not from this one's.
        Assert.Same(whole, next.Whole);
    }

    [Fact]
    public void ACompilationWithMostAssembliesReadAgainMakesItsOwn()
    {
        ManagedAssembly[] All() => [.. Enumerable.Range(0, 9).Select(number => Read($"Lib{number}", $"public class Type{number};"))];
        new HeldMaterializationFactory(new MetadataCompilationMaterializationFactory(), new MaterializationRenewer(), new(), _first).Create(Snapshot(All()));
        var next = new HeldAssemblies();

        var made = new HeldMaterializationFactory(new MetadataCompilationMaterializationFactory(), new MaterializationRenewer(), _first, next).Create(Snapshot(All()));

        Assert.Same(made, next.Whole);
        Assert.NotSame(_first.Whole, next.Whole);
    }

    // A changed assembly with a definition that has the key of an unchanged one's. Neither the tables nor the validation read the unchanged
    // assembly again, and both have to find it.
    [Fact]
    public void ADefinitionOfAChangedAssemblyWithTheKeyOfAnUnchangedOneIsFound()
    {
        var library = Read("Lib", "public class Helper { public static int Help() => 1; }");
        var before = Snapshot(Read("App", App), library);
        var held = new HeldMaterializationFactory(new MetadataCompilationMaterializationFactory(), new MaterializationRenewer(), new(), _first);
        Validator(new(), _first).Validate(before, new MetadataTypeRepositoryFactory(held).Create(before), Symbols.Instance);
        var edited = Read("App", App);
        var foreign = library.Methods.Values.First();
        ((Dictionary<int, MethodDefinitionModel>)edited.Methods).Add(-1, foreign);
        var now = Snapshot(edited, library);

        Assert.Throws<ArgumentException>("definitions", () => new HeldMaterializationFactory(new None(), new MaterializationRenewer(), _first, new()).Create(now));
        var next = new HeldAssemblies();
        var types = new MetadataTypeRepositoryFactory(new MetadataCompilationMaterializationFactory()).Create(before);
        Assert.Contains($"'App' defines '{foreign.Key}', which is another assembly's",
            Assert.Throws<CompilerException>(() => Validator(_first, next).Validate(now, types, Symbols.Instance)).Message, StringComparison.Ordinal);
        Assert.Empty(next.Validated);
    }

    [Fact]
    public void TwoAssembliesOfOneIdentityAreFound()
    {
        var before = Snapshot(Read("Lib", "public class Helper;"));
        var types = new MetadataTypeRepositoryFactory(new MetadataCompilationMaterializationFactory()).Create(before);
        Validator(new(), _first).Validate(before, types, Symbols.Instance);

        Assert.Contains("duplicate assembly identity 'Lib'", Assert.Throws<CompilerException>(() =>
            Validator(_first, new()).Validate(before with { Assemblies = [.. before.Assemblies, Read("Lib", "public class Other;")] }, types, Symbols.Instance)).Message,
            StringComparison.Ordinal);
    }

    // The definitions of the assemblies that changed, and only those. One that is gone is validated again when it is back.
    [Fact]
    public void EachAssemblyIsValidatedWhenItIsNewOrRead()
    {
        var (app, library) = (Read("App", App), Read("Lib", "public class Helper;"));
        var seen = new List<string[]>();
        var both = Snapshot(app, library);
        var second = new HeldAssemblies();
        var third = new HeldAssemblies();
        var fourth = new HeldAssemblies();

        Seeing(new(), _first).Validate(both, null!, Symbols.Instance);
        Seeing(_first, second).Validate(Snapshot(Read("App", App), library), null!, Symbols.Instance);
        Seeing(second, third).Validate(Snapshot(app), null!, Symbols.Instance);
        Seeing(third, fourth).Validate(both, null!, Symbols.Instance);
        Seeing(fourth, new()).Validate(both, null!, Symbols.Instance);

        Assert.Equal([["App", "Lib"], ["App"], ["App"], ["Lib"], []], seen);

        HeldMetadataInvariantValidator Seeing(HeldAssemblies last, HeldAssemblies next) => new(new Seen(metadata =>
        {
            var assemblies = metadata.Types.Select(static type => type.Key.Assembly.Name).Distinct().Order().ToArray();
            Assert.All(metadata.Methods, method => Assert.Contains(method.Key.Assembly.Name, assemblies));
            seen.Add(assemblies);
        }), _exceptions, last, next);
    }

    [Fact]
    public void NullsAreRefused()
    {
        var whole = new MetadataCompilationMaterializationFactory();
        var renewer = new MaterializationRenewer();
        var validator = Validator(new(), new());

        Assert.Throws<ArgumentNullException>("whole", () => new HeldMaterializationFactory(null!, renewer, new(), new()));
        Assert.Throws<ArgumentNullException>("renewer", () => new HeldMaterializationFactory(whole, null!, new(), new()));
        Assert.Throws<ArgumentNullException>("last", () => new HeldMaterializationFactory(whole, renewer, null!, new()));
        Assert.Throws<ArgumentNullException>("next", () => new HeldMaterializationFactory(whole, renewer, new(), null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => new HeldMaterializationFactory(whole, renewer, new(), new()).Create(null!));
        Assert.Throws<ArgumentNullException>("earlier", () => renewer.Renew(null!, Snapshot(Read("App", App))));
        Assert.Throws<ArgumentNullException>("snapshot", () => renewer.Renew(whole.Create(Snapshot(Read("App", App))), null!));
        Assert.Throws<ArgumentNullException>("metadata", () => validator.Validate(null!, null!, null!));
        Assert.Throws<ArgumentNullException>("definitions", () => new HeldMetadataInvariantValidator(null!, _exceptions, new(), new()));
        Assert.Throws<ArgumentNullException>("exceptions", () => new HeldMetadataInvariantValidator(new MetadataInvariantValidator(_exceptions), null!, new(), new()));
        Assert.Throws<ArgumentNullException>("last", () => new HeldMetadataInvariantValidator(new MetadataInvariantValidator(_exceptions), _exceptions, null!, new()));
        Assert.Throws<ArgumentNullException>("next", () => new HeldMetadataInvariantValidator(new MetadataInvariantValidator(_exceptions), _exceptions, new(), null!));
    }

    private HeldMetadataInvariantValidator Validator(HeldAssemblies last, HeldAssemblies next) => new(new MetadataInvariantValidator(_exceptions), _exceptions, last, next);

    // Every key and name that either compilation has: what the other lacks is in neither table.
    private static void AssertSame(MetadataCompilationMaterialization expected, MetadataCompilationMaterialization found, ManagedAssembly[] assemblies)
    {
        foreach (var assembly in assemblies)
        {
            AssertTable(expected.Types, found.Types, assembly.Types.Values.Select(static type => type.Key));
            AssertTable(expected.Fields, found.Fields, assembly.Fields.Values.Select(static field => field.Key));
            AssertTable(expected.Methods, found.Methods, assembly.Methods.Values.Select(static method => method.Key));
            AssertTable(expected.Properties, found.Properties, assembly.Properties.Values.Select(static property => property.Key));
            Assert.Equal(expected.TypesByName.HasTypesOf(assembly.Identity.Name), found.TypesByName.HasTypesOf(assembly.Identity.Name));
            foreach (var name in assembly.Types.Values.Select(static type => type.FullName))
            {
                Assert.Equal(expected.TypesByFullName.Find(name).ToArray(), found.TypesByFullName.Find(name).ToArray(), ReferenceEqualityComparer.Instance);
                foreach (var owner in assemblies.Select(static owner => owner.Identity.Name))
                {
                    Assert.Equal(expected.TypesByName.TryGetValue(owner, name, out var type), found.TypesByName.TryGetValue(owner, name, out var same));
                    Assert.Same(type, same);
                }
            }
        }
        Assert.Equal(expected.AllTypes, found.AllTypes);
        Assert.Equal(expected.Assemblies, found.Assemblies);
        Assert.Equal(expected.MetadataAssemblies.OrderBy(static assembly => assembly.Key), found.MetadataAssemblies.OrderBy(static assembly => assembly.Key));
    }

    private static void AssertTable<T>(DefinitionTable<T> expected, DefinitionTable<T> found, IEnumerable<EntityKey> keys)
        where T : class
    {
        foreach (var key in keys)
        {
            Assert.Equal(expected.TryGetValue(key, out var definition), found.TryGetValue(key, out var same));
            Assert.Same(definition, same);
        }
    }

    private ManagedAssembly Read(string name, string source)
    {
        var assembly = _loader.Load(_assets.CompileSource(name, source), ImmutableDictionary<string, string>.Empty);
        _read.Add(assembly);
        return assembly;
    }

    private static MetadataCompilationSnapshot Snapshot(params ManagedAssembly[] assemblies) => new([.. assemblies], assemblies[0].Identity,
        [.. assemblies.SelectMany(static assembly => assembly.Types.Values)], [.. assemblies.SelectMany(static assembly => assembly.Methods.Values)],
        [.. assemblies[0].Methods.Values.Where(method => method.Key.Assembly == assemblies[0].Identity)]);

    // An edit makes no whole tables.
    private sealed class None : IMetadataCompilationMaterializationFactory
    {
        public MetadataCompilationMaterialization Create(MetadataCompilationSnapshot snapshot) => throw new InvalidOperationException("the tables were made anew");
    }

    private sealed class Seen(Action<MetadataCompilationSnapshot> see) : IMetadataInvariantValidator
    {
        public void Validate(MetadataCompilationSnapshot metadata, ITypeRepository types, ISymbolFormatter symbols) => see(metadata);
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public static Symbols Instance { get; } = new();

        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
