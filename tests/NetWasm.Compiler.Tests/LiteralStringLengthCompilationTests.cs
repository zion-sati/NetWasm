// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A literal's Length is a constant once inlining passes the literal on, as `"&#x0".AsSpan().TryCopyTo(destination)`
// passes it to AsSpan, whose span takes the literal's length (LiteralStringLengthRewriter): no method below reads a
// string's length at any level, so a copy of a literal's chars copies a constant size, which the levels that inline
// small blocks copy as that many bytes. HTML's entities (Entity), a single prefix through a span, a string and UTF-8,
// CopyTo, and a span local that is not a literal's copy as desktop .NET 11 does at every level.
public sealed class LiteralStringLengthCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            // DefaultHtmlEncoder's EncodeUtf16 shape: literal entities copied into the destination.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Entity(int value, Span<char> destination)
            {
                if (value == '<')
                {
                    if (!"&lt;".AsSpan().TryCopyTo(destination)) { goto OutOfSpace; }
                    return 4;
                }
                else if (value == '&')
                {
                    if (!"&amp;".AsSpan().TryCopyTo(destination)) { goto OutOfSpace; }
                    return 5;
                }
                return value;
            OutOfSpace:
                return -1;
            }

            // A single literal copy.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Prefix(Span<char> destination) =>
                "&#x0".AsSpan().TryCopyTo(destination) ? 4 : -1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PrefixString(Span<char> destination) =>
                "&#x0".TryCopyTo(destination) ? 4 : -1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PrefixUtf8(Span<byte> destination) =>
                "&#x0"u8.TryCopyTo(destination) ? 4 : -1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PrefixCopyTo(Span<char> destination)
            {
                "&#x0".AsSpan().CopyTo(destination);
                return destination[3];
            }

            // A span local the copy reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Local(ReadOnlySpan<char> source, Span<char> destination)
            {
                var head = source.Slice(1);
                return head.TryCopyTo(destination) ? head.Length : -1;
            }

            public static int Run(int input)
            {
                Span<char> buffer = stackalloc char[8];
                var result = Entity('<' + input % 3, buffer) * 7 + buffer[1];
                result = result * 31 + Entity('&', buffer.Slice(0, input % 6)) + buffer[2];
                result = result * 31 + Prefix(buffer.Slice(input % 2)) + buffer[3];
                result = result * 31 + Local("abcdef", buffer.Slice(0, 4 + input % 3)) + buffer[4];
                result = result * 31 + PrefixString(buffer.Slice(input % 2)) + buffer[3];
                Span<byte> bytes = stackalloc byte[8];
                result = result * 31 + PrefixUtf8(bytes.Slice(input % 5)) + bytes[3];
                result = result * 31 + PrefixCopyTo(buffer.Slice(input % 3));
                return result;
            }
        }
        """;

    // As .NET 11 computes them.
    public static TheoryData<int, int> Cases => new()
    {
        { 0, -513153670 },
        { 1, 1096147885 },
        { 2, -1347826279 },
        { 3, -445161308 },
        { 5, 2011089193 },
        { 13, 1096145343 },
    };

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LiteralsCopyTheirConstantLengthAsDesktopDoes(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"LiteralStringLength_{optimization}", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        if (optimization != FinalWasmOptimization.O0)
        {
            string[] literals = ["Entity", "Prefix", "PrefixString", "PrefixUtf8", "PrefixCopyTo"];
            var reading = literals.Where(name => Assert.Single(compilation.Program.Methods.Values, method =>
                    method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == name).Body.Instructions
                .Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                {
                    Value: { DeclaringType.CanonicalName: "primitive:string", Definition.Name: "get_Length" },
                }));
            Assert.Empty(reading);
        }
        foreach (var (input, expected) in Cases.Select(static row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                compilation.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, compilation.StaticDataEnd));
        }
    }
}
