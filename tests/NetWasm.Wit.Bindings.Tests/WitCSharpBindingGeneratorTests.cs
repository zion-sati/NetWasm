// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;

using NetWasm.Wit.Bindings.TypeDefinitions;

namespace NetWasm.Wit.Bindings.Tests;

public sealed class WitCSharpBindingGeneratorTests
{
    [Fact]
    public void ResolvesRecordFieldCollisionsInOrdinaryBindings()
    {
        var point = new WitTypeDefinition(
            0,
            "point",
            Json(
                """
                {"record":{"fields":[
                    {"name":"point","type":"u32"},
                    {"name":"point-field","type":"u32"}
                ]}}
                """),
            0);
        var function = new WitFunction(
            "round-trip",
            [new WitParameter("value", new WitTypeReference.Defined(0))],
            new WitTypeReference.Defined(0),
            new WitFunctionKind("freestanding"));
        var @interface = new WitInterface(
            0,
            "host",
            "example:smoke@1.0.0",
            ImmutableDictionary<string, int>.Empty.Add("point", 0),
            [function]);
        var world = new WitWorld(
            0,
            "smoke",
            "example:smoke@1.0.0",
            [new WitWorldItem("example:smoke/host@1.0.0", 0, null)],
            []);
        var package = new WitPackage(
            0,
            "example:smoke@1.0.0",
            ImmutableDictionary<string, int>.Empty,
            ImmutableDictionary<string, int>.Empty);
        var document = new WitDocument([package], [@interface], [world], [point], "{}");

        var source = WitBindingCompositionRoot.Create().Generate(document, world);

        Assert.Contains("unchecked((int)value.PointField_));", source, StringComparison.Ordinal);
        Assert.Contains("unchecked((int)value.PointField));", source, StringComparison.Ordinal);
    }

    [Fact]
    public void EmitsTagNamedVariantFactoryForOrdinaryBindings()
    {
        var variant = new WitTypeDefinition(
            0,
            "choice",
            Json(
                """
                {"variant":{"cases":[
                    {"name":"tag","type":null},
                    {"name":"tag-case","type":null}
                ]}}
                """),
            0);
        var function = new WitFunction(
            "get-choice",
            [],
            new WitTypeReference.Defined(0),
            new WitFunctionKind("freestanding"));
        var @interface = new WitInterface(
            0,
            "host",
            "example:smoke@1.0.0",
            ImmutableDictionary<string, int>.Empty.Add("choice", 0),
            [function]);
        var world = new WitWorld(
            0,
            "smoke",
            "example:smoke@1.0.0",
            [new WitWorldItem("example:smoke/host@1.0.0", 0, null)],
            []);
        var package = new WitPackage(
            0,
            "example:smoke@1.0.0",
            ImmutableDictionary<string, int>.Empty,
            ImmutableDictionary<string, int>.Empty);
        var document = new WitDocument([package], [@interface], [world], [variant], "{}");

        var source = WitBindingCompositionRoot.Create().Generate(document, world);

        Assert.Contains(
            "public static Choice TagCase_() => new() { Tag = ChoiceTag.Tag };",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "public static Choice TagCase() => new() { Tag = ChoiceTag.TagCase };",
            source,
            StringComparison.Ordinal);
        Assert.Contains("0 => Choice.TagCase_()", source, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratesDeterministicSynchronousImportExportAndOwnedTypes()
    {
        var document = Document(
            new WitFunction(
                "transform-value",
                [new WitParameter("input-value", new WitTypeReference.Defined(0))],
                new WitTypeReference.Defined(1),
                new WitFunctionKind("freestanding")),
            new WitFunction(
                "run",
                [new WitParameter("value", new WitTypeReference.Primitive("u32"))],
                new WitTypeReference.Primitive("u32"),
                new WitFunctionKind("freestanding")));
#pragma warning disable CA1859 // This test verifies the binding generator contract.
        IWitCSharpBindingGenerator generator = CreateGenerator();
#pragma warning restore CA1859

        var first = generator.Generate(document, document.Worlds[0]);
        var second = generator.Generate(document, document.Worlds[0]);
        var composed = WitBindingCompositionRoot.Create()
            .Generate(document, document.Worlds[0]);

        Assert.Equal(first, second);
        Assert.Equal(first, composed);
        Assert.Contains("namespace NetWasm.Wit.Example.Smoke._1._0._0;", first,
            StringComparison.Ordinal);
        Assert.Contains("public readonly struct Point", first, StringComparison.Ordinal);
        Assert.Contains("public static WitResult<Point, string> TransformValue(Point inputValue)",
            first, StringComparison.Ordinal);
        Assert.Contains("private static extern void __CanonicalExampleSmokeHost100_TransformValue(int __f0, nuint __result);",
            first, StringComparison.Ordinal);
        Assert.Contains("[WitExport(\"run\")]", first,
            StringComparison.Ordinal);
        Assert.Contains("[WitImport(\"example:smoke/host@1.0.0\", \"transform-value\")]",
            first, StringComparison.Ordinal);
        Assert.Contains("public static partial uint Run(uint value);", first,
            StringComparison.Ordinal);
        // A synchronous export may not block before it returns, so a blocking wait inside it throws.
        Assert.Contains("using var __synchronous = CanonicalAbi.EnterSynchronousExport();", first,
            StringComparison.Ordinal);
    }

    // An async func import is lowered with `async`: the binding awaits the subtask its call
    // starts, then lifts the result the callee wrote through its pointer.
    [Fact]
    public void AsyncImportsAwaitTheirAsyncLoweredSubtask()
    {
        var import = new WitFunction(
            "transform-value",
            [new("input-value", new WitTypeReference.Defined(0))],
            new WitTypeReference.Defined(1),
            new WitFunctionKind("async-freestanding"));
        var export = new WitFunction(
            "run",
            [new("value", new WitTypeReference.Primitive("u32"))],
            new WitTypeReference.Primitive("u32"),
            new WitFunctionKind("freestanding"));
        var document = Document(import, export);

        var source = CreateGenerator().Generate(document, document.Worlds[0]);

        Assert.Contains("public static async global::System.Threading.Tasks.Task<WitResult<Point, string>> TransformValue(Point inputValue)",
            source, StringComparison.Ordinal);
        Assert.Contains("await CanonicalAbi.AwaitSubtask(__CanonicalExampleSmokeHost100_TransformValue(", source,
            StringComparison.Ordinal);
        Assert.Contains("[ComponentBuiltIn(\"example:smoke/host@1.0.0\", \"[async-lower]transform-value\")]",
            source, StringComparison.Ordinal);
        Assert.Contains("private static extern int __CanonicalExampleSmokeHost100_TransformValue(int __f0, nuint __result);",
            source, StringComparison.Ordinal);
    }

    // A program that never cancels calls the overload without a token, and links nothing for cancelling.
    [Theory]
    [InlineData("input-value", "inputValue", "cancellationToken")]
    [InlineData("cancellation-token", "cancellationToken", "cancellationToken_")]
    public void AsyncImportsHaveAnOverloadWithAToken(string parameter, string name, string token)
    {
        var import = new WitFunction(
            "transform-value",
            [new(parameter, new WitTypeReference.Primitive("u32"))],
            null,
            new WitFunctionKind("async-freestanding"));
        var export = new WitFunction("run", [], null, new WitFunctionKind("freestanding"));
        var document = Document(import, export);

        var source = CreateGenerator().Generate(document, document.Worlds[0]);

        const string Method = "public static async global::System.Threading.Tasks.Task TransformValue";
        Assert.Contains($"{Method}(uint {name})", source, StringComparison.Ordinal);
        Assert.Contains($"{Method}(uint {name}, global::System.Threading.CancellationToken {token})", source, StringComparison.Ordinal);
        Assert.Contains($"{token}.ThrowIfCancellationRequested();", source, StringComparison.Ordinal);
        Assert.Contains($", null, {token});", source, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, "private static extern .* __CanonicalExampleSmokeHost100_TransformValue"));
    }

    // An async func export is lifted with a callback: the start hands the user's Task to the
    // event loop, the completion lowers its result into task.return, the callback forwards events.
    [Fact]
    public void AsyncExportsLiftWithACallbackAndReturnThroughTaskReturn()
    {
        var import = new WitFunction(
            "transform-value",
            [new("input-value", new WitTypeReference.Defined(0))],
            new WitTypeReference.Defined(1),
            new WitFunctionKind("freestanding"));
        var export = new WitFunction(
            "run",
            [new("value", new WitTypeReference.Primitive("u32"))],
            new WitTypeReference.Primitive("string"),
            new WitFunctionKind("async-freestanding"));
        var document = Document(import, export);

        var source = CreateGenerator().Generate(document, document.Worlds[0]);

        foreach (var expected in new[]
        {
            "public static partial global::System.Threading.Tasks.Task<string> Run(uint value);",
            "[ComponentExport(\"[async-lift]run\")]",
            "return CanonicalAbi.StartExportTask(Run(__managed0), __Return__Run);",
            "var result = ((global::System.Threading.Tasks.Task<string>)__task).GetAwaiter().GetResult();",
            "[ComponentBuiltIn(\"[export]$root\", \"[task-return]run\")]",
            "private static extern void __TaskReturn__Run(nuint __f0, nuint __f1);",
            "[ComponentExport(\"[callback][async-lift]run\")]",
            "CanonicalAbi.DeliverExportEvent(eventCode, waitable, payload);",
        })
        {
            Assert.Contains(expected, source, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("WitPostReturn(\"run\")", source, StringComparison.Ordinal);
        // An async-typed task may block.
        Assert.DoesNotContain("EnterSynchronousExport", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ConstructorRejectsMissingCapabilities()
    {
        var valid = CreateCapabilities();

        Assert.Throws<ArgumentNullException>(() => new WitCSharpBindingGenerator(
            null!, valid.TypeDeclarations, valid.BindingMethods, valid.Marshalling,
            valid.Syntax, valid.Writers, valid.Definitions));
        Assert.Throws<ArgumentNullException>(() => new WitCSharpBindingGenerator(
            valid.Validator, null!, valid.BindingMethods, valid.Marshalling,
            valid.Syntax, valid.Writers, valid.Definitions));
        Assert.Throws<ArgumentNullException>(() => new WitCSharpBindingGenerator(
            valid.Validator, valid.TypeDeclarations, null!, valid.Marshalling,
            valid.Syntax, valid.Writers, valid.Definitions));
        Assert.Throws<ArgumentNullException>(() => new WitCSharpBindingGenerator(
            valid.Validator, valid.TypeDeclarations, valid.BindingMethods, null!,
            valid.Syntax, valid.Writers, valid.Definitions));
        Assert.Throws<ArgumentNullException>(() => new WitCSharpBindingGenerator(
            valid.Validator, valid.TypeDeclarations, valid.BindingMethods, valid.Marshalling,
            null!, valid.Writers, valid.Definitions));
        Assert.Throws<ArgumentNullException>(() => new WitCSharpBindingGenerator(
            valid.Validator, valid.TypeDeclarations, valid.BindingMethods, valid.Marshalling,
            valid.Syntax, null!, valid.Definitions));
        Assert.Throws<ArgumentNullException>(() => new WitCSharpBindingGenerator(
            valid.Validator, valid.TypeDeclarations, valid.BindingMethods, valid.Marshalling,
            valid.Syntax, valid.Writers, null!));
    }

    [Fact]
    public void GeneratesDirectWorldImportsInCanonicalRootModule()
    {
        var function = new WitFunction(
            "ping",
            [new WitParameter("value", new WitTypeReference.Primitive("u32"))],
            new WitTypeReference.Primitive("u32"),
            new WitFunctionKind("freestanding"));
        var document = Document(function, function);
        var world = document.Worlds[0] with
        {
            Imports = [new WitWorldItem("ping", null, function)],
        };

        var bindings = CreateGenerator().Generate(document, world);

        Assert.Contains("[WitImport(\"ping\")]", bindings,
            StringComparison.Ordinal);
    }

    // Every function the world imports directly is a member of one class,
    // which a class per function would declare again.
    [Fact]
    public void GeneratesTheWorldsDirectImportsInOneClass()
    {
        var ping = new WitFunction(
            "ping",
            [new WitParameter("value", new WitTypeReference.Primitive("u32"))],
            new WitTypeReference.Primitive("u32"),
            new WitFunctionKind("freestanding"));
        var pong = ping with { Name = "pong" };
        var document = Document(ping, ping);
        var world = document.Worlds[0] with
        {
            Imports = [new WitWorldItem("ping", null, ping), new WitWorldItem("example:smoke/host@1.0.0", 0, null), new WitWorldItem("pong", null, pong)],
        };

        var bindings = CreateGenerator().Generate(document, world);

        Assert.Single(bindings.Split('\n'), line => line == "public static partial class SmokeImports");
        Assert.Contains("[WitImport(\"ping\")]", bindings, StringComparison.Ordinal);
        Assert.Contains("[WitImport(\"pong\")]", bindings, StringComparison.Ordinal);
        Assert.Contains("public static partial class HostImports", bindings, StringComparison.Ordinal);
    }

    // A type alias crosses as the type it names: an alias of u64, or an alias
    // of that alias, is the cast u64 is, not a copy through memory, whether a
    // world's own function or an interface's takes or returns it.
    [Fact]
    public void AnAliasCrossesAsTheTypeItNames()
    {
        var u64 = new WitTypeReference.Primitive("u64");
        var count = new WitTypeReference.Defined(2);
        var total = new WitTypeReference.Defined(3);
        static WitFunction Function(string name, WitTypeReference type) =>
            new(name, [new WitParameter("value", type)], type, new WitFunctionKind("freestanding"));
        var document = Document(Function("plain", u64), Function("run", u64));
        document = document with
        {
            Interfaces =
            [
                document.Interfaces[0] with
                {
                    Types = document.Interfaces[0].Types.Add("count", 2),
                    Functions = [Function("plain", u64), Function("counted", count)],
                },
            ],
            Types =
            [
                .. document.Types,
                new WitTypeDefinition(2, "count", Json("""{"type":"u64"}"""), 0),
                new WitTypeDefinition(3, "total", Json("""{"type":2}"""), null) { OwnerWorld = 0 },
            ],
        };
        var world = document.Worlds[0] with
        {
            Imports =
            [
                new WitWorldItem("example:smoke/host@1.0.0", 0, null),
                new WitWorldItem("direct", null, Function("direct", u64)),
                new WitWorldItem("aliased", null, Function("aliased", total)),
            ],
            Exports = [new WitWorldItem("run", null, Function("run", u64)), new WitWorldItem("served", null, Function("served", total))],
            Types = ImmutableDictionary<string, int>.Empty.Add("total", 3),
        };

        var bindings = CreateGenerator().Generate(document, world);

        Assert.DoesNotContain("__CanonicalFlat", bindings, StringComparison.Ordinal);
        Assert.DoesNotContain("__CanonicalMarshalling", bindings, StringComparison.Ordinal);
        Assert.Equal(Method(bindings, "Plain"), Method(bindings, "Counted").Replace("Counted", "Plain"));
        Assert.Equal(Method(bindings, "Direct"), Method(bindings, "Aliased").Replace("Aliased", "Direct"));
        Assert.Equal(Method(bindings, "__Canonical__Run"),
            Method(bindings, "__Canonical__Served").Replace("Served", "Run"));
    }

    // The text of the generated method with this name, up to its closing brace.
    private static string Method(string bindings, string name)
    {
        var start = bindings.IndexOf($" {name}(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"no method {name}");
        var end = bindings.IndexOf("\n    }\n", start, StringComparison.Ordinal);
        return bindings[start..end];
    }

    [Fact]
    public void UsesTheSelectedNamespace()
    {
        var function = new WitFunction("ping", [], null, new WitFunctionKind("freestanding"));
        var document = Document(function, function);

        var generator = CreateGenerator();

        Assert.Contains("\nnamespace My.Bindings;\n", generator.Generate(document, document.Worlds[0], "My.Bindings"),
            StringComparison.Ordinal);
        Assert.Contains("\nnamespace NetWasm.Wit.Example.Smoke._1._0._0;\n", generator.Generate(document, document.Worlds[0]),
            StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratesManagedStringAdaptersAndExportPostReturn()
    {
        var function = new WitFunction(
            "echo",
            [new WitParameter("value", new WitTypeReference.Primitive("string"))],
            new WitTypeReference.Primitive("string"),
            new WitFunctionKind("freestanding"));
        var document = Document(function, function);
        var world = document.Worlds[0] with
        {
            Imports = [new WitWorldItem("echo", null, function)],
            Exports = [new WitWorldItem("echo", null, function)],
        };

        var bindings = CreateGenerator().Generate(document, world);

        Assert.Contains("public static string Echo(string value)", bindings,
            StringComparison.Ordinal);
        Assert.Contains("private static extern void __Canonical__Echo(nuint __f0, nuint __f1, nuint __result);",
            bindings, StringComparison.Ordinal);
        Assert.Contains("[WitPostReturn(\"echo\")]", bindings,
            StringComparison.Ordinal);
        Assert.Contains("CanonicalAbi.Free(CanonicalAbi.ReadAddress(__result, 0));",
            bindings, StringComparison.Ordinal);
    }

    private static WitDocument Document(WitFunction import, WitFunction export)
    {
        var types = ImmutableArray.Create(
            new WitTypeDefinition(
                0,
                "point",
                Json("""{"record":{"fields":[{"name":"x","type":"s32"}]}}"""),
                0),
            new WitTypeDefinition(
                1,
                null,
                Json("""{"result":{"ok":0,"err":"string"}}"""),
                null));
        var @interface = new WitInterface(
            0,
            "host",
            "example:smoke@1.0.0",
            ImmutableDictionary.CreateRange(new[]
            {
                new KeyValuePair<string, int>("point", 0),
            }),
            [import]);
        var world = new WitWorld(
            0,
            "smoke",
            "example:smoke@1.0.0",
            [new WitWorldItem("example:smoke/host@1.0.0", 0, null)],
            [new WitWorldItem("run", null, export)]);
        return new WitDocument(
            [new WitPackage(0, "example:smoke@1.0.0",
                ImmutableDictionary<string, int>.Empty,
                ImmutableDictionary<string, int>.Empty)],
            [@interface],
            [world],
            types,
            "{}");
    }

    private static WitCSharpBindingGenerator CreateGenerator() =>
        new WitCSharpBindingGenerator(
            new WitWorldValidator(),
            new WitTypeDeclarationWriter(new WitBindingSyntaxFormatter(new WitTypeDefinitionClassifier()), new CodeWriterFactory(), new NetWasm.Wit.Bindings.Aliases.WitAliasValidator(new WitBindingSyntaxFormatter(new WitTypeDefinitionClassifier())), new WitTypeDefinitionClassifier()),
            WitBindingWriterFixture.Create(),
            WitCanonicalMarshallingWriterFixture.Create(),
            new WitBindingSyntaxFormatter(new WitTypeDefinitionClassifier()),
            new CodeWriterFactory(),
            new WitTypeDefinitionClassifier());

    private static (
        IWitWorldValidator Validator,
        IWitTypeDeclarationWriter TypeDeclarations,
        IWitBindingMethodWriter BindingMethods,
        IWitCanonicalMarshallingWriter Marshalling,
        IWitBindingSyntaxFormatter Syntax,
        ICodeWriterFactory Writers,
        IWitTypeDefinitionClassifier Definitions) CreateCapabilities()
    {
        var definitions = new WitTypeDefinitionClassifier();
        var syntax = new WitBindingSyntaxFormatter(definitions);
        return (
            new WitWorldValidator(),
            new WitTypeDeclarationWriter(
                syntax,
                new CodeWriterFactory(),
                new NetWasm.Wit.Bindings.Aliases.WitAliasValidator(syntax),
                definitions),
            WitBindingWriterFixture.Create(),
            WitCanonicalMarshallingWriterFixture.Create(),
            syntax,
            new CodeWriterFactory(),
            definitions);
    }

    private static JsonElement Json(string value)
    {
        using var document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }
}
