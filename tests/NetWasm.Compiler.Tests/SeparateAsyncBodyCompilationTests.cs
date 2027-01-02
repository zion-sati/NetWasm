// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;
using static InliningHints;

// A program that uses NetWasm.App's libraries, as the runtime pack ships them, awaits its methods' separate bodies unless
// the program itself uses an API that changes an ambient context: several of those libraries name types of System.Threading,
// other types of which change one.
public sealed class SeparateAsyncBodyCompilationTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;", false)]
    public void AwaitsCallSeparateBodiesAmongTheShippedLibraries(string statement, bool separates)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("SeparateBodies", $$"""
            using System.Collections.Immutable;
            using System.IO;
            using System.Runtime.CompilerServices;
            using System.Text.Json;
            using System.Threading.Channels;
            using System.Threading.Tasks;
            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static async Task<int> Once(ChannelReader<int> reader) => await reader.ReadAsync() + 1;
                private static async Task<int> Twice(ChannelReader<int> reader) => await Once(reader) + await Once(reader);
                public static int Run(int input)
                {
                    {{statement}}
                    var channel = Channel.CreateUnbounded<int>();
                    foreach (var value in ImmutableArray.Create(input, input * 2, input * 3)) channel.Writer.TryWrite(value);
                    var sum = Twice(channel.Reader).GetAwaiter().GetResult() + Once(channel.Reader).GetAwaiter().GetResult();
                    using var stream = new MemoryStream();
                    using (var writer = new Utf8JsonWriter(stream)) writer.WriteNumberValue(sum);
                    return sum * 10 + (int)stream.Length;
                }
            }
            """, TestAssets.RepositorySdkVersion, "latest", optimize: true, features: ["runtime-async=on"]);
        var references = TestAssets.WithFrameworkReferences(assembly, [assets.CoreLib]);
        Assert.Contains(references, static path => Path.GetFileName(path) == "System.Threading.dll");

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [.. references], "EntryPoint", "Run", [new("run", "EntryPoint", "Run")],
            Optimization: FinalWasmOptimization.O3,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0"));

        // An async method whose body is separate is two functions of its name: the entry, and the body awaits call.
        var functions = FunctionNames(result.ApplicationModule).ToArray();
        Assert.Equal(separates ? 2 : 1, functions.Count(static name => name == "EntryPoint::Once"));
        Assert.Equal(332, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32, result.StaticDataEnd));
    }
}
