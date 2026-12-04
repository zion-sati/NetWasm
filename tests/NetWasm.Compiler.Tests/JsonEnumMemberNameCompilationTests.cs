// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// System.Text.Json reads [JsonStringEnumMemberName] through member reflection, which NetWasm does not have: a program
// that serializes an enum whose field carries it fails the build with NW1020, naming the enum and each such field,
// rather than writing and reading the value under the field's own name. An enum the program does not serialize, and
// the same enum without the attribute, compile.
public sealed class JsonEnumMemberNameCompilationTests
{
    private const string Source = """
        using System;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using System.Text.Json.Serialization.Metadata;

        namespace Fixture;

        public enum Color { Light, ATTRIBUTE Dark, Darker }

        public enum Unserialized { [JsonStringEnumMemberName("first")] First, Second }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var options = new JsonSerializerOptions();
                var info = JsonMetadataServices.CreateValueInfo<Color>(options, JsonMetadataServices.GetEnumConverter<Color>(options));
                return JsonSerializer.Serialize((Color)input, info).Length + (int)Unserialized.Second;
            }
        }
        """;

    [Fact]
    public void AnEnumTheProgramSerializesWithTheAttributeFailsTheBuildByName()
    {
        var failure = Assert.Throws<CompilerException>(() => Compile(
            Source.Replace("ATTRIBUTE", "[JsonStringEnumMemberName(\"darkish\")]", System.StringComparison.Ordinal)));

        Assert.Equal(DiagnosticCode.UnreadableMemberAttribute, failure.Diagnostic.Code);
        Assert.Contains("Fixture.Color.Dark", failure.Message, System.StringComparison.Ordinal);
        Assert.DoesNotContain("Unserialized", failure.Message, System.StringComparison.Ordinal);
    }

    [Fact]
    public void TheSameEnumWithoutTheAttributeCompiles() =>
        Compile(Source.Replace("ATTRIBUTE", "", System.StringComparison.Ordinal));

    private static void Compile(string source)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("JsonEnumMemberNameFixture", source);
        NetWasmCompiler.Compile(new CompilerOptions(assembly,
            [.. TestAssets.WithFrameworkReferences(assembly, [assets.CoreLib])], "Fixture.EntryPoint", "Run", [],
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            Optimization: FinalWasmOptimization.Oz)
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty
                .Add("System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault", false),
        });
    }
}
