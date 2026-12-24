// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Under the loops policy (Os, Oz), a value type's instance methods called on a local's address inline where that frees
// the local: the body takes its address only as their receiver and every one of them is within the leaf budget and does
// not allocate. HTML's entities copied from literal spans with TryCopyTo (Entity) and a sliced span local's TryCopyTo
// (Sliced) then keep no value frame. A local whose address the body also passes by reference (Shared) stays in memory,
// so its TryCopyTo stays a call and the frame stays, and so does a method that passes its own receiver on (Passed's
// Tally.Record): inlined, it would pass the local's address in its place. Meter.Mid inlines alone on its local
// (MidOnly) and stays a call beside a callee that allocates, is past the leaf budget, is NoInlining or has an exception
// region, any of which stays a call. A UTF-8 literal's TryCopyTo (Utf8) inlines
// too, and its span, built over the literal's pointer, splits (PointerSpanSplitCompilationTests). Every result is
// desktop .NET 11's.
public sealed partial class ReceiverLocalInliningCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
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
                else if (value == '"')
                {
                    if (!"&quot;".AsSpan().TryCopyTo(destination)) { goto OutOfSpace; }
                    return 6;
                }
                return value;
            OutOfSpace:
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Utf8(Span<byte> destination) =>
                "&#x0"u8.TryCopyTo(destination) ? 4 : -1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sliced(ReadOnlySpan<char> source, Span<char> destination)
            {
                var head = source.Slice(1);
                return head.TryCopyTo(destination) ? head.Length : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Shared(ReadOnlySpan<char> source, Span<char> destination)
            {
                var head = source.Slice(1);
                var copied = head.TryCopyTo(destination) ? head.Length : -1;
                return copied * 10 + Skip(ref head);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Skip(ref ReadOnlySpan<char> span)
            {
                span = span.Slice(1);
                return span.Length;
            }

            // A method that passes its own receiver on leaves the local in memory, inlined or not, so it stays a call.
            private struct Tally
            {
                public int Count;
                public int Total;

                public void Record(int value)
                {
                    var scaled = value * 3 + (value >> 2) - (value & 5);
                    Total += scaled ^ (scaled >> 3);
                    Add(ref this, scaled > 7 ? 2 : 1);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Add(ref Tally tally, int step) => tally.Count += step;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Passed(int input)
            {
                var tally = new Tally();
                tally.Record(input);
                tally.Record(input * 5 + 1);
                return tally.Count * 1000 + tally.Total;
            }

            // Mid is past the small limit but within the leaf budget, uses its receiver in place and does not
            // allocate, so alone on its local it inlines; beside a call that stays a call it stays one too.
            private struct Meter
            {
                public int A;
                public int B;

                public int Mid(int value)
                {
                    var scaled = value * 5 + A;
                    B += scaled ^ (scaled >> 3);
                    return scaled - B;
                }

                public object[] Allocate(int value)
                {
                    var length = (A ^ value) & 3;
                    B += length * 7 + (value >> 2);
                    var items = new object[length + 1];
                    items[0] = B;
                    return items;
                }

                public int Large(int value)
                {
                    var total = A * 31 + value;
                    total ^= total >> 7;
                    total += B * 13;
                    total ^= total << 3;
                    total = total * 17 + (value >> 1);
                    total ^= total >> 11;
                    total += A * 7;
                    total ^= total << 5;
                    total = total * 29 + (value & 255);
                    total ^= total >> 13;
                    B = total;
                    return total;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Pinned(int value) => A + value;

                public int Guarded(int value)
                {
                    try
                    {
                        return A / value;
                    }
                    catch (DivideByZeroException)
                    {
                        return B;
                    }
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MidOnly(int input)
            {
                var meter = default(Meter);
                meter.A = input;
                return meter.Mid(input) * 3 + meter.Mid(input + 1);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MidAllocating(int input)
            {
                var meter = default(Meter);
                meter.A = input;
                return meter.Mid(input) * 3 + meter.Allocate(input).Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MidLarge(int input)
            {
                var meter = default(Meter);
                meter.A = input;
                return meter.Mid(input) * 3 + meter.Large(input);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MidPinned(int input)
            {
                var meter = default(Meter);
                meter.A = input;
                return meter.Mid(input) * 3 + meter.Pinned(input);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MidGuarded(int input)
            {
                var meter = default(Meter);
                meter.A = input;
                return meter.Mid(input) * 3 + meter.Guarded(input & 2);
            }

            public static int Run(int input)
            {
                Span<char> buffer = stackalloc char[8];
                var result = Entity('<' + input % 3, buffer) * 7 + buffer[1];
                result = result * 31 + Entity('"', buffer.Slice(0, input % 7)) + buffer[2];
                result = result * 31 + Sliced("abcdef", buffer.Slice(0, 4 + input % 3)) + buffer[4];
                result = result * 31 + Shared("ghijkl", buffer.Slice(0, 3 + input % 4)) + buffer[3];
                Span<byte> bytes = stackalloc byte[8];
                result = result * 31 + Utf8(bytes.Slice(input % 5)) + bytes[3];
                result = result * 31 + Passed(input);
                result = result * 31 + MidOnly(input) + MidAllocating(input) * 7 + MidLarge(input) * 11;
                result = result * 31 + MidPinned(input) + MidGuarded(input) * 13;
                return result;
            }
        }
        """;

    private static readonly string[] MidCallers = ["MidOnly", "MidAllocating", "MidLarge", "MidPinned", "MidGuarded"];

    // As .NET 11 computes them.
    public static TheoryData<int, int> Cases => new()
    {
        { 0, -193496776 },
        { 1, -847222051 },
        { 2, 742370860 },
        { 3, -730939314 },
        { 5, 2128153948 },
        { 13, -1895153197 },
    };

    [Theory]
    [InlineData(FinalWasmOptimization.O2, ManagedMethodInlining.Loops)]
    [InlineData(FinalWasmOptimization.Oz, ManagedMethodInlining.Auto)]
    public void ReceiverCallsThatFreeTheirLocalInline(FinalWasmOptimization optimization, ManagedMethodInlining inlining)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ReceiverLocalInlining_{optimization}", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization,
            OptimizationOverrides: new(ManagedMethodInlining: inlining)));

        Assert.Equal(
            new Dictionary<string, bool> { ["Entity"] = false, ["Utf8"] = false, ["Sliced"] = false, ["Shared"] = true },
            Framed(assets, compilation, ["Entity", "Utf8", "Sliced", "Shared"]));
        Assert.True(Calls(compilation, "Passed", "Record"));
        // Mid inlines alone, and stays a call beside an allocating, a large, a NoInlining or a guarded callee.
        Assert.Equal(
            new Dictionary<string, bool>
            {
                ["MidOnly"] = false,
                ["MidAllocating"] = true,
                ["MidLarge"] = true,
                ["MidPinned"] = true,
                ["MidGuarded"] = true,
            },
            MidCallers.ToDictionary(static name => name, name => Calls(compilation, name, "Mid")));
        foreach (var (input, expected) in Cases.Select(static row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                compilation.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, compilation.StaticDataEnd));
        }
    }

    // Whether the EntryPoint method still calls the named method.
    private static bool Calls(CompilationResult compilation, string caller, string callee) =>
        Assert.Single(compilation.Program.Methods.Values, method =>
                method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == caller).Body.Instructions
            .Any(instruction => instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: var name } && name == callee);

    // Whether each EntryPoint method enters a value frame.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result, string[] names)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(function => names.Any(name => function.Name == "$EntryPoint::" + name))
            .ToDictionary(static function => function.Name["$EntryPoint::".Length..], static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}
