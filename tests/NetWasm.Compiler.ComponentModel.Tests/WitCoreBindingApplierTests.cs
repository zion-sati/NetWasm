// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Worlds;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class WitCoreBindingApplierTests
{
    [Fact]
    public void RejectsMembersUnderAnotherNamespaceThanTheWorldKeys()
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument("math-alias");

        var failure = Assert.Throws<CompilerException>(() =>
            Applier().Apply(
                document,
                world,
                """
                (module
                  (export "cm32p2|example:worker/math-api@1|add-value" (func 2))
                  (export "cm32p2|example:worker/math-api@1|add-value_post" (func 3))
                )
                """));

        Assert.Contains("'math-alias' has no exact core binding namespace", failure.Message,
            StringComparison.Ordinal);
    }


    [Fact]
    public void RejectsTruncatedMemberInventories()
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument("math-alias");

        var failure = Assert.Throws<CompilerException>(() =>
            Applier().Apply(
                document,
                world,
                """
                (module
                  (export "cm32p2|math-alias|add-value" (func 0))
                )
                """));

        Assert.Contains("no exact core binding namespace and member inventory",
            failure.Message,
            StringComparison.Ordinal);
    }


    [Fact]
    public void RejectsAWorldThatDoesNotBelongToTheDocument()
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument("math-alias");
        var detached = world with { Id = 99, Name = "detached" };

        var failure = Assert.Throws<CompilerException>(() =>
            Applier().Apply(
                document,
                detached,
                """
                (module
                  (export "cm32p2|math-alias|add-value" (func 0))
                  (export "cm32p2|math-alias|add-value_post" (func 1))
                )
                """));

        Assert.Contains("does not belong", failure.Message, StringComparison.Ordinal);
    }


    [Fact]
    public void InterfaceWithoutCoreMembersUsesItsWorldKey()
    {
        var definition = new WitInterface(
            0,
            "empty",
            "example:worker@1.0.0",
            [],
            []);
        var world = new WitWorld(
            0,
            "application",
            "example:worker@1.0.0",
            [],
            [new("empty-alias", 0, null)]);
        var document = WitCoreBindingDocuments.Document(definition, world, []);

        var resolved = Applier().Apply(document, world, "(module)");

        Assert.Equal(
            "empty-alias",
            Assert.Single(new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(resolved, "application").Exports).CoreBindingName);
    }


    [Theory]
    [InlineData(" ")]
    [InlineData("(import \"cm32p2|math-alias\"")]
    [InlineData("(import \"cm32p2|math-alias\" \"add-value")]
    [InlineData("(export \"cm32p2|math-alias|add-value")]
    public void RejectsEmptyOrMalformedToolInventories(string inventory)
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument("math-alias");

        Assert.Throws<CompilerException>(() =>
            Applier().Apply(document, world, inventory));
    }


    [Fact]
    public void IgnoresUnrelatedAndIncompleteCoreNamespaces()
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument("math-alias");

        var resolved = Applier().Apply(
            document,
            world,
            """
            (module
              (import "other" "ignored" (func))
              (import "cm32p2" "ignored" (func))
              (import "cm32p2|" "ignored" (func))
              (export "other|ignored" (func 0))
              (export "cm32p2|missing-separator" (func 1))
              (export "cm32p2||missing-namespace" (func 2))
              (export "cm32p2|missing-member|" (func 3))
              (export "cm32p2|math-alias|add-value" (func 4))
              (export "cm32p2|math-alias|add-value_post" (func 5))
            )
            """);

        Assert.Equal(
            "math-alias",
            Assert.Single(new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(resolved, "application").Exports).CoreBindingName);
    }


    [Fact]
    public void RootFunctionsAndNonResourceTypesNeedNoCoreNamespace()
    {
        using var scalarKind = JsonDocument.Parse("\"u32\"");
        using var recordKind = JsonDocument.Parse("{\"record\":{\"fields\":[]}}");
        var definition = new WitInterface(
            0,
            "empty",
            "example:worker@1.0.0",
            ImmutableDictionary<string, int>.Empty
                .Add("value", 0)
                .Add("record", 1),
            []);
        var world = new WitWorld(
            0,
            "application",
            "example:worker@1.0.0",
            [new("configure", null, new("configure", [], null, new("freestanding")))],
            [new("empty-alias", 0, null)]);
        var document = WitCoreBindingDocuments.Document(
            definition,
            world,
            [
                new(0, "value", scalarKind.RootElement.Clone(), 0),
                new(1, "record", recordKind.RootElement.Clone(), 0),
            ]);

        var resolved = new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(Applier().Apply(document, world, "(module)"), "application");

        Assert.Equal(string.Empty, Assert.Single(resolved.Imports).CoreBindingName);
        Assert.Equal("empty-alias",
            Assert.Single(resolved.Exports).CoreBindingName);
    }


    [Fact]
    public void ResolvesImportedResourceDropNamespace()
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
            [new("object-api", 0, null)],
            []);
        var document = WitCoreBindingDocuments.Document(
            definition,
            world,
            [new(0, "widget", resourceKind.RootElement.Clone(), 0)]);

        var resolved = new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(Applier().Apply(
            document,
            world,
            """
            (module
              (import "cm32p2|object-api" "widget_drop" (func))
            )
            """), "application");

        Assert.Equal("object-api", Assert.Single(resolved.Imports).CoreBindingName);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (document, world) = WitCoreBindingDocuments.FunctionDocument("math-alias");

        Assert.Throws<ArgumentNullException>(() => new WitCoreBindingApplier(null!));
        Assert.Throws<ArgumentNullException>(() => Applier().Apply(null!, world, "(module)"));
        Assert.Throws<ArgumentNullException>(() => Applier().Apply(document, null!, "(module)"));
    }

    private static WitCoreBindingApplier Applier() => new(new WitCoreBindingInventoryReader());
}
