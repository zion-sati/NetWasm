// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The program names no exception but Exception and tells them apart by HResult, so only the intrinsic's own requirement
// brings in the type it throws. Without the type the call would trap instead of reaching the catch.
public sealed class IntrinsicExceptionCompilationTests
{
    [Theory]
    [InlineData("value.ToByte(null)", 0x80131516, WasmTarget.Wasm32)]
    [InlineData("value.ToByte(null)", 0x80131516, WasmTarget.Wasm64)]
    [InlineData("value.ToUInt64(null)", 0x80131516, WasmTarget.Wasm32)]
    [InlineData("value.ToDateTime(null)", 0x80004002, WasmTarget.Wasm32)]
    [InlineData("Enum.GetValues(typeof(Holder<>.Kind))", 0x80131515, WasmTarget.Wasm32)]
    [InlineData("((Func<IFormatProvider, sbyte>)value.ToSByte)(null!)", 0x80131516, WasmTarget.Wasm32)]
    [InlineData("((Func<int, int>)new int[1].GetLength)(5)", 0x80131508, WasmTarget.Wasm32)]
    public void AnIntrinsicBringsInTheExceptionItThrows(string call, uint error, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        const string name = "IntrinsicExceptionFixture";
        var assembly = assets.CompileOptimizedSource(name, $$"""
            using System;
            namespace {{name}};

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    IConvertible value = (Number)(-input * 1000);
                    try { _ = {{call}}; return 1; }
                    catch (Exception caught) { return caught.HResult == {{(int)error}} ? input + 1 : 2; }
                }
            }

            public enum Number { One = 1 }
            public class Holder<T> { public enum Kind { One } }
            """);
        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], $"{name}.EntryPoint", "Run",
            [new("run", $"{name}.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, 41, target, result.StaticDataEnd));
    }
}
