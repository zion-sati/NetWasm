// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Encoding.UTF8 replaces invalid bytes, so a program that decodes with it never throws a DecoderFallbackException.
// UTF8Encoding picks its fallback from _isThrowException, which only its two-argument constructor writes: where that
// constructor is unreached, nothing writes the field, its reads fold to false, and the exception fallback (and the
// formatting of its message) is not part of the program. A program that constructs a throwing UTF8Encoding keeps it.
public sealed class Utf8DecodingPayForUseCompilationTests
{
    private const string ExceptionFallback = "[NetWasm.CoreLib]System.Text.DecoderExceptionFallbackBuffer";
    private const string ReplacementFallback = "[NetWasm.CoreLib]System.Text.DecoderReplacementFallbackBuffer";

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Os)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void DecodingWithEncodingUtf8CarriesNoExceptionFallback(WasmTarget target, FinalWasmOptimization optimization)
    {
        var reachable = Reachable(Decoding, target, optimization);

        // The program does decode with a fallback: the check is not vacuous.
        Assert.Contains(reachable, method => method.StartsWith(ReplacementFallback, StringComparison.Ordinal));
        Assert.DoesNotContain(reachable, method => method.StartsWith(ExceptionFallback, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    public void AThrowingUtf8EncodingKeepsTheExceptionFallback(WasmTarget target, FinalWasmOptimization optimization)
    {
        var reachable = Reachable(Decoding.Replace(
            "Encoding encoding = Encoding.UTF8;",
            "Encoding encoding = input > 100 ? new UTF8Encoding(false, true) : Encoding.UTF8;",
            StringComparison.Ordinal), target, optimization);

        Assert.Contains(reachable, method => method.StartsWith(ExceptionFallback, StringComparison.Ordinal));
    }

    private static string[] Reachable(string source, WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("Utf8DecodingPayForUseFixture", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "Fixture.EntryPoint", "Run",
            [], Target: target, Optimization: optimization,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));
        return result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(body => body.Method.CanonicalName)
            .ToArray();
    }

    private const string Decoding = """
        using System.Text;

        namespace Fixture;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Encoding encoding = Encoding.UTF8;
                var bytes = new byte[] { 0x68, (byte)(0x80 + input % 3), 0xc3, 0xa9 };
                return encoding.GetString(bytes).Length;
            }
        }
        """;
}
