// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

using static WitCatalogShapes;

public sealed class WitInterfaceCatalogBuilderTests
{
    // The builder composed of its real actors: a deterministic catalog of the imported interfaces with their exact
    // signatures.
    [Fact]
    public void BuildsDeterministicImportedInterfaceCatalogWithExactSignatures()
    {
        var zeta = Interface(0, "zeta",
            Function("z-last", [new("value", new WitTypeReference.Primitive("string"))], null),
            Function("a-first", [], new WitTypeReference.Primitive("u32")));
        var alpha = Interface(1, "alpha", Function("run", [], null));
        var exported = Function("main", [], null);
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11",
            [new("zeta", 0, null), new("alpha", 1, null)],
            [new("run", null, exported)]);
        var document = new WitDocument([], [zeta, alpha], [world], [], "{\"canonical\":true}");
        var interfaceFormatter = new WitInterfaceSpecifierFormatter();
        var builder = new WitInterfaceCatalogBuilder(
            new WitWorldValidator(),
            new WitCatalogWorldItemValidator(),
            new WitWorldSpecifierFormatter(),
            interfaceFormatter,
            new WitInterfaceFunctionBuilder(new WitTypeIdentityFormatter(interfaceFormatter)));

        var catalog = builder.Build(document, world);

        Assert.Equal("wasi:cli/command@0.2.11", catalog.World);
        Assert.Equal(document.NormalizedJson, catalog.NormalizedWitJson);
        Assert.Collection(catalog.Interfaces,
            contract =>
            {
                Assert.Equal("wasi:test/alpha@1.2.3", contract.Module);
                var function = Assert.Single(contract.Functions);
                Assert.Equal(contract.Module, function.Interface);
                Assert.Equal("run", function.Name);
            },
            contract =>
            {
                Assert.Equal("wasi:test/zeta@1.2.3", contract.Module);
                Assert.Equal(["a-first", "z-last"], contract.Functions.Select(function => function.Name));
            });
    }

    [Fact]
    public void EachImportedInterfaceHasItsFunctionsBuiltForItsModule()
    {
        var fixture = new Fixture();
        var api = Interface(0, "api", Function("run", [], null));
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [new("api", 0, null)], []);
        var document = new WitDocument([], [api], [], [], "{}");

        var catalog = fixture.Create().Build(document, world);

        Assert.Equal(["items", "world", "functions"], fixture.Order);
        var (builtDocument, definition, module) = Assert.Single(fixture.Calls);
        Assert.Same(document, builtDocument);
        Assert.Same(api, definition);
        Assert.Equal("wasi:test/api@1.2.3", module);
        Assert.Equal("built:wasi:test/api@1.2.3", Assert.Single(Assert.Single(catalog.Interfaces).Functions).Name);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputsBeforeDelegation()
    {
        var fixture = new Fixture();
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [], []);
        var document = new WitDocument([], [], [world], [], "{}");

        Assert.Throws<ArgumentNullException>(() => new WitInterfaceCatalogBuilder(
            null!, fixture.Items, new WitWorldSpecifierFormatter(), new WitInterfaceSpecifierFormatter(), fixture.Functions));
        Assert.Throws<ArgumentNullException>(() => new WitInterfaceCatalogBuilder(
            fixture.Worlds, null!, new WitWorldSpecifierFormatter(), new WitInterfaceSpecifierFormatter(), fixture.Functions));
        Assert.Throws<ArgumentNullException>(() => new WitInterfaceCatalogBuilder(
            fixture.Worlds, fixture.Items, null!, new WitInterfaceSpecifierFormatter(), fixture.Functions));
        Assert.Throws<ArgumentNullException>(() => new WitInterfaceCatalogBuilder(
            fixture.Worlds, fixture.Items, new WitWorldSpecifierFormatter(), null!, fixture.Functions));
        Assert.Throws<ArgumentNullException>(() => new WitInterfaceCatalogBuilder(
            fixture.Worlds, fixture.Items, new WitWorldSpecifierFormatter(), new WitInterfaceSpecifierFormatter(), null!));
        Assert.Throws<ArgumentNullException>(() => fixture.Create().Build(null!, world));
        Assert.Throws<ArgumentNullException>(() => fixture.Create().Build(document, null!));
        Assert.Empty(fixture.Order);
    }

    [Fact]
    public void RejectsDefaultCollectionsAndMissingNormalizedSourceBeforeValidation()
    {
        var fixture = new Fixture();
        var builder = fixture.Create();
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [], []);
        var document = new WitDocument([], [], [], [], "{}");

        AssertContractFailure(() => builder.Build(document with { Interfaces = default }, world));
        AssertContractFailure(() => builder.Build(document with { Types = default }, world));
        AssertContractFailure(() => builder.Build(document, world with { Imports = default }));
        AssertContractFailure(() => builder.Build(document, world with { Exports = default }));
        AssertContractFailure(() => builder.Build(document with { NormalizedJson = " " }, world));
        Assert.Empty(fixture.Order);
    }

    [Fact]
    public void StopsWhenTheWorldItemsAreInvalidBeforeTheWorldIsValidated()
    {
        var fixture = new Fixture { ItemFailure = new InvalidOperationException() };
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [new("api", 0, null)], []);

        Assert.Same(fixture.ItemFailure, Assert.Throws<InvalidOperationException>(() =>
            fixture.Create().Build(new([], [Interface(0, "api")], [], [], "{}"), world)));
        Assert.Equal(["items"], fixture.Order);
    }

    [Fact]
    public void StopsWhenWorldValidationFails()
    {
        var fixture = new Fixture { WorldFailure = new InvalidOperationException() };
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [new("api", 0, null)], []);

        Assert.Same(fixture.WorldFailure, Assert.Throws<InvalidOperationException>(() =>
            fixture.Create().Build(new([], [Interface(0, "api")], [], [], "{}"), world)));
        Assert.Equal(["items", "world"], fixture.Order);
        Assert.Empty(fixture.Calls);
    }

    [Fact]
    public void RejectsDirectImportsAndDuplicateModules()
    {
        var fixture = new Fixture();
        var directWorld = new WitWorld(0, "command", "wasi:cli@0.2.11",
            [new("run", null, Function("run", [], null))], []);
        AssertContractFailure(() => fixture.Create().Build(new([], [], [], [], "{}"), directWorld));

        var first = Interface(0, "api", Function("run", [], null));
        var second = Interface(1, "api", Function("other", [], null));
        var duplicateWorld = new WitWorld(0, "command", "wasi:cli@0.2.11",
            [new("first", 0, null), new("second", 1, null)], []);
        AssertContractFailure(() => fixture.Create().Build(new([], [first, second], [], [], "{}"), duplicateWorld));
    }

    private sealed class Fixture
    {
        public List<string> Order { get; } = [];

        public Exception? ItemFailure { get; init; }

        public Exception? WorldFailure { get; init; }

        public Items Items => new(this);

        public Worlds Worlds => new(this);

        public Functions Functions => new(Order, _calls);

        public List<(WitDocument Document, WitInterface Definition, string Module)> Calls => _calls;

        private readonly List<(WitDocument Document, WitInterface Definition, string Module)> _calls = [];

        public WitInterfaceCatalogBuilder Create() => new(
            Worlds, Items, new WitWorldSpecifierFormatter(), new WitInterfaceSpecifierFormatter(), Functions);
    }

    private sealed class Items(Fixture fixture) : IWitCatalogWorldItemValidator
    {
        public void Validate(WitDocument document, WitWorld world)
        {
            fixture.Order.Add("items");
            if (fixture.ItemFailure is not null) throw fixture.ItemFailure;
        }
    }

    private sealed class Worlds(Fixture fixture) : IWitWorldValidator
    {
        public void Validate(WitDocument document, WitWorld world)
        {
            fixture.Order.Add("world");
            if (fixture.WorldFailure is not null) throw fixture.WorldFailure;
        }
    }

    private sealed class Functions(
        List<string> order,
        List<(WitDocument Document, WitInterface Definition, string Module)> calls) : IWitInterfaceFunctionBuilder
    {
        public ImmutableArray<WitInterfaceFunction> Build(WitDocument document, WitInterface definition, string module)
        {
            order.Add("functions");
            calls.Add((document, definition, module));
            return [new WitInterfaceFunction(module, "built:" + module, [], [])];
        }
    }
}
