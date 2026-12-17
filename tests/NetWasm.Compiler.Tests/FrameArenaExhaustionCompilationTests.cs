// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A frame the value-frame arena cannot hold is a stack overflow, and the program fails fast, as desktop .NET's does.
// Wasmtime's memory.grow returns -1 where Node's throws, so only Wasmtime shows the arena running out: the second
// stackalloc below cannot be had once the first holds half of wasm32's 4 GiB. Before, the arena returned address 0, the
// Span covered memory from address 0, the write landed at address 16 and the program exited 0. The blocks are not
// zeroed, so the first is never touched and the test stays small.
public sealed class FrameArenaExhaustionCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class Program
        {
            [SkipLocalsInit]
            public static int Main()
            {
                Span<byte> first = stackalloc byte[int.MaxValue - 100];
                Span<byte> second = stackalloc byte[int.MaxValue - 100];
                second[16] = 0x5A;
                Console.WriteLine("ran past an exhausted frame arena");
                return first.Length - second.Length;
            }
        }
        """;

    [Fact]
    public async Task StackallocBeyondMemoryFailsFast()
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, Source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Synchronous);

        var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
            assets.Root, component);

        Assert.DoesNotContain("ran past", output, StringComparison.Ordinal);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("wasm trap: wasm `unreachable` instruction executed", error, StringComparison.Ordinal);
    }
}
