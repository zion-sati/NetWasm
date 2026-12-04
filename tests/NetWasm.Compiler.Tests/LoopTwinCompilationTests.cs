// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A span loop's copy without null checks leaves the original loop to the method's loop twin at O1 to O3 (LoopTwins), and
// keeps it beside the copy at Os and Oz; O0 versions nothing. A span whose reference is 0 with elements fails the test,
// and the twin's checked loop throws NullReferenceException at its first read, as O0 does: the stack trace shows the
// method once, at that read's line, since the twin records its locations in the method's frame.
public sealed class LoopTwinCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        namespace LoopTwinTraces;
        public static class EntryPoint
        {
            private static readonly byte[] Bytes = new byte[32];

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Scan(Span<byte> data)
            {
                var total = 0;
                for (var index = 0; index < data.Length; index++)
                {
        #line 201 "Twin.cs"
                    total = total * 31 + data[index];
        #line default
                }
                return total;
            }

            public static int Run(int input)
            {
                if (input == 0) return Scan(Bytes);
                try
                {
                    return Scan(MemoryMarshal.CreateSpan(ref Unsafe.NullRef<byte>(), 4));
                }
                catch (NullReferenceException error)
                {
                    var trace = error.StackTrace ?? "";
                    var frames = trace.Split("Scan").Length - 1;
                    return frames * 10 + (trace.Contains("Twin.cs:line 201") ? 1 : 0);
                }
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    public void TheTwinRunsInTheMethodsFrameAtTheLineThatThrew(FinalWasmOptimization optimization, bool twinned)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithPortablePdb("LoopTwinTraces", Source, optimize: true);
        var options = new CompilerOptions(assembly, [assets.CoreLib], "LoopTwinTraces.EntryPoint", "Run", [],
            Optimization: optimization, EmitStackTrace: true, ProjectDirectory: assets.Directory);

        var compilation = NetWasmCompiler.Compile(options);

        var scan = compilation.Program.Methods.Values.Single(static body => body.Method.Definition.Name == "Scan" && body.Method.Definition.LoopTwinOf is null).Method.Definition.Key;
        Assert.Equal(twinned, compilation.Program.Methods.Values.Any(body => body.Method.Definition.LoopTwinOf == scan));
        int Execute(int input) => ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, input,
            WasmTarget.Wasm32, compilation.StaticDataEnd, ImmutableDictionary<string, string>.Empty, timeZoneAssetPath: null,
            methodSymbols: compilation.MethodSymbols!.Bytes);
        Assert.Equal((0, 11), (Execute(0), Execute(1)));
    }
}
