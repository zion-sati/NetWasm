// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A using block whose try holds nothing that may raise (locals, loops, a return) enters its finally only through
// leaves. Where the finally stays a handler (None and O0, which clone no finally), the receivers its Dispose dispatches
// to are the ones stored before the try: receiver flow found none reaching the finally, so the dispatch had no target
// and threw InvalidCastException. The second method's finally dispatches to either of two types.
public sealed class FinallyEnteredByLeaveCompilationTests
{
    private const string Source = """
        using System;

        public sealed class Resource : IDisposable
        {
            public static int Disposed;

            public void Dispose() => Disposed += 1;
        }

        public sealed class Other : IDisposable
        {
            public static int Disposed;

            public void Dispose() => Disposed += 10;
        }

        public static class EntryPoint
        {
            public static int Run(int input) =>
                Loop(input) * 1000 + Choose(input) * 100 + Choose(input - 3) + Resource.Disposed + Other.Disposed;

            private static int Loop(int input)
            {
                var result = 0;
                var item = 0;
                using (new Resource())
                {
                    do
                    {
                        for (var index = 0; index < input; index++)
                        {
                            if (index < item)
                            {
                                continue;
                            }

                            if (index == item)
                            {
                                result += index;
                                break;
                            }

                            return -1;
                        }

                        item++;
                    }
                    while (item < input);
                }

                return result;
            }

            private static int Choose(int input)
            {
                IDisposable disposable = input > 2 ? new Resource() : new Other();
                var result = 0;
                using (disposable)
                {
                    for (var index = 0; index < input; index++)
                    {
                        result += index;
                    }
                }

                return result;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None, true, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, true, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, false, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O1, true, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, false, WasmTarget.Wasm32)]
    public void AFinallyOnlyLeavesEnterDisposesWhatTheTryHeld(FinalWasmOptimization optimization, bool optimizedIl,
        WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var name = $"FinallyEnteredByLeave_{optimization}_{optimizedIl}_{target}";
        var assembly = optimizedIl ? assets.CompileOptimizedSource(name, Source) : assets.CompileSource(name, Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        // Loop(4) is 0 + 1 + 2 + 3; Choose(4) disposes a Resource and sums 0..3; Choose(1) disposes an Other. Loop and
        // Choose(4) dispose a Resource each.
        Assert.Equal(6 * 1000 + 6 * 100 + 0 + 2 + 10,
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, target, result.StaticDataEnd));
    }
}
