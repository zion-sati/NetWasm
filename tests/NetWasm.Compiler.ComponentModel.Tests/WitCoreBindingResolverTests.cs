// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class WitCoreBindingResolverTests
{
    [Fact]
    public void ConstructorRejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new WitCoreBindingResolver(
            null!,
            new WitWorldSpecifierFormatter(),
            Applier()));
        Assert.Throws<ArgumentNullException>(() => new WitCoreBindingResolver(
            new RecordingTools(0, "(module)", string.Empty),
            null!,
            Applier()));
        Assert.Throws<ArgumentNullException>(() => new WitCoreBindingResolver(
            new RecordingTools(0, "(module)", string.Empty),
            new WitWorldSpecifierFormatter(),
            null!));
    }


    // The core module names an interface by its world key: its package path


    // with the compatibility version, an inline interface's name, or the name


    // of `export math-alias: math-api;`.


    [Theory]
    [InlineData("example:worker/math-api@1.0.0", "example:worker/math-api@1",
        "example:worker/math-api@1")]
    [InlineData("example:worker/math-api", "example:worker/math-api", "example:worker/math-api")]
    [InlineData("math-api", "math-api", "math-api")]
    [InlineData("math-alias", "math-alias", "math-alias")]
    public void ResolvesQualifiedAndNamedWorldBindingsFromTheCoreInventory(
        string worldItemName,
        string physicalName,
        string expected)
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument(worldItemName);
        var tools = new RecordingTools(
            0,
            $"""
            (module
              (export "cm32p2|{physicalName}|add-value" (func 0))
              (export "cm32p2|{physicalName}|add-value_post" (func 1))
            )
            """,
            string.Empty);
        var resolver = new WitCoreBindingResolver(
            tools,
            new WitWorldSpecifierFormatter(),
            Applier());

        var resolved = resolver.Resolve("fixture.wit", document, world);

        Assert.Equal(expected,
            Assert.Single(new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(resolved, "application").Exports).CoreBindingName);
        Assert.Equal(
            ["component", "embed", "fixture.wit", "--world",
                "example:worker/application@1.0.0", "--dummy", "-t"],
            Assert.Single(tools.Invocations));
    }


    [Fact]
    public void ResolvesResourceOnlyAliasesFromExportResourceImports()
    {
        using var resourceKind = JsonDocument.Parse("\"resource\"");
        var definition = new WitInterface(
            0,
            "objects",
            "example:worker@1.0.0",
            ImmutableDictionary<string, int>.Empty.Add("widget", 0),
            []);
        var world = new WitWorld(
            0,
            "application",
            "example:worker@1.0.0",
            [],
            [new WitWorldItem("object-api", 0, null)]);
        var document = WitCoreBindingDocuments.Document(
            definition,
            world,
            [new WitTypeDefinition(
                0, "widget", resourceKind.RootElement.Clone(), 0)]);
        var resolver = new WitCoreBindingResolver(
            new RecordingTools(
                0,
                """
                (module
                  (import "cm32p2|_ex_object-api" "widget_new" (func))
                  (import "cm32p2|_ex_object-api" "widget_rep" (func))
                  (import "cm32p2|_ex_object-api" "widget_drop" (func))
                  (export "cm32p2|object-api|widget_dtor" (func 0))
                )
                """,
                string.Empty),
            new WitWorldSpecifierFormatter(),
            Applier());

        var resolved = resolver.Resolve("fixture.wit", document, world);

        Assert.Equal("object-api",
            Assert.Single(new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(resolved, "application").Exports).CoreBindingName);
    }


    [Fact]
    public void KeepsImportAndExportNamespaceInventoriesSeparate()
    {
        var function = new WitFunction(
            "run", [], null, new WitFunctionKind("freestanding"));
        var package = "example:worker@1.0.0";
        var input = new WitInterface(0, "input", package, [], [function]);
        var output = new WitInterface(1, "output", package, [], [function]);
        var world = new WitWorld(
            0,
            "application",
            package,
            [new WitWorldItem("example:worker/input@1.0.0", 0, null)],
            [new WitWorldItem("example:worker/output@1.0.0", 1, null)]);
        var document = new WitDocument(
            [new WitPackage(
                0,
                package,
                ImmutableDictionary<string, int>.Empty
                    .Add("input", 0)
                    .Add("output", 1),
                ImmutableDictionary<string, int>.Empty.Add("application", 0))],
            [input, output],
            [world],
            [],
            "{}");
        var resolver = new WitCoreBindingResolver(
            new RecordingTools(
                0,
                """
                (module
                  (import "cm32p2|example:worker/input@1" "run" (func))
                  (export "cm32p2|example:worker/output@1|run" (func 0))
                  (export "cm32p2|example:worker/output@1|run_post" (func 1))
                )
                """,
                string.Empty),
            new WitWorldSpecifierFormatter(),
            Applier());

        var resolved = new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(resolver.Resolve("fixture.wit", document, world), "application");

        Assert.Equal("example:worker/input@1",
            Assert.Single(resolved.Imports).CoreBindingName);
        Assert.Equal("example:worker/output@1",
            Assert.Single(resolved.Exports).CoreBindingName);
    }


    // The inventory's namespace for the world key must hold exactly the


    // interface's members; another namespace with them does not stand in.


    [Fact]
    public void RejectsMultiplePlacementsOfOneSemanticInterface()
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument(
            "first",
            new WitWorldItem("second", 0, null));
        var resolver = new WitCoreBindingResolver(
            new RecordingTools(
                0,
                """
                (module
                  (export "cm32p2|first|add-value" (func 0))
                  (export "cm32p2|second|add-value" (func 1))
                )
                """,
                string.Empty),
            new WitWorldSpecifierFormatter(),
            Applier());

        var exception = Assert.Throws<CompilerException>(() =>
            resolver.Resolve("fixture.wit", document, world));

        Assert.Contains("multiple world placements", exception.Message,
            StringComparison.Ordinal);
    }


    [Fact]
    public void RejectsMissingOrFailedCoreInventories()
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument("math-alias");
        var missing = new WitCoreBindingResolver(
            new RecordingTools(0, "(module)", string.Empty),
            new WitWorldSpecifierFormatter(),
            Applier());
        var missingFailure = Assert.Throws<CompilerException>(() =>
            missing.Resolve("fixture.wit", document, world));
        Assert.Contains("no exact core binding namespace", missingFailure.Message,
            StringComparison.Ordinal);

        var failed = new WitCoreBindingResolver(
            new RecordingTools(1, string.Empty, "bad\nworld"),
            new WitWorldSpecifierFormatter(),
            Applier());
        var toolFailure = Assert.Throws<CompilerException>(() =>
            failed.Resolve("fixture.wit", document, world));
        Assert.Contains("invalid WIT core binding inventory: bad world",
            toolFailure.Message, StringComparison.Ordinal);

        var unknown = new WitCoreBindingResolver(
            new RecordingTools(1, string.Empty, " \r\n"),
            new WitWorldSpecifierFormatter(),
            Applier());
        var unknownFailure = Assert.Throws<CompilerException>(() =>
            unknown.Resolve("fixture.wit", document, world));
        Assert.Contains("wasm-tools reported an unknown error", unknownFailure.Message,
            StringComparison.Ordinal);
    }

    private static WitCoreBindingApplier Applier() => new(new WitCoreBindingInventoryReader());

    private sealed class RecordingTools(
        int exitCode,
        string output,
        string error) : IWasmTools
    {
        public List<string[]> Invocations { get; } = [];

        public ToolResult Run(params IEnumerable<string> arguments)
        {
            Invocations.Add(arguments.ToArray());
            return new(exitCode, output, error);
        }
    }
}
