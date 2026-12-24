// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A static method's tail calls of itself become a loop at the optimizing levels, as an optimized Release build's JIT
// makes them, and stay calls at O0, as a Debug build keeps them. The results are desktop .NET's either way, with
// arguments that trade places, structs that hold a reference and narrow integers among them; only the depth recursion
// can reach differs, which optimization.md lists among the differences between levels. A method that passes its own
// local's address to itself keeps its calls at every level.
public sealed class SelfTailCallCompilationTests
{
    // The fixture's namespace and source; SelfTailCallRootsGcTests runs the same source under GC stress.
    internal const string Namespace = "SelfTailCalls";

    internal const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace SelfTailCalls;

        public sealed class Node
        {
            public readonly Node? Next;
            public readonly int Value;

            public Node(Node? next, int value)
            {
                Next = next;
                Value = value;
            }
        }

        public struct Tagged
        {
            public int Count;
            public string Text;
        }

        public struct Pair
        {
            public int A;
            public string Name;
        }

        public struct Point
        {
            public long X;
            public long Y;
        }

        public struct Box
        {
            public Point Inner;
        }

        public static class EntryPoint
        {
            // Ackermann as the micro benchmark writes it: two tail calls of itself and a call whose result is an argument.
            private static int Acker(int m, int n)
            {
                if (m == 0) return n + 1;
                if (n == 0) return Acker(m - 1, 1);
                return Acker(m - 1, Acker(m, n - 1));
            }

            // The first two arguments trade places on each call.
            private static int Swap(int a, int b, int depth) => depth == 0 ? a * 31 + b : Swap(b, a + depth, depth - 1);

            // Struct arguments, one holding a reference, trade places on each call; the third is passed on as it is, and
            // the fourth's nested field is read through the struct it is in.
            private static int Structs(Pair first, Pair second, Point point, Box box, int depth) =>
                depth == 0
                    ? first.A * 7 + second.A * 3 + first.Name.Length * 5 + second.Name.Length + (int)(point.X - point.Y) +
                        (int)box.Inner.Y
                    : Structs(second, first, point, box, depth - 1);

            private static long Sum(long n, long total) => n == 0 ? total : Sum(n - 1, total + n);

            // Reference parameters: a string that grows and an object each step replaces with a boxed value.
            private static int Words(string text, object? last, int n) =>
                n == 0 ? text.Length * 10 + (last is int value ? value : -1) : Words(text + n.ToString(), n * 3, n - 1);

            private static readonly string[] s_suffixes = ["a", "bc", "def"];
            private static Node? s_sink;

            // Garbage that reuses what a collection freed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Churn(int seed)
            {
                for (var index = 0; index < 8; index++) s_sink = new Node(null, -seed - index);
            }

            // Sums a list by recursion that is not a tail call.
            private static int Total(Node? node) => node is null ? 0 : node.Value + Total(node.Next);

            // Each step allocates a node over the one it was given, and a longer tag.
            private static int Chain(Node? head, string tag, int n)
            {
                if (n == 0) return Total(head) * 7 + tag.Length;
                Churn(n);
                return Chain(new Node(head, n * 3 + tag.Length), tag + s_suffixes[n % 3], n - 1);
            }

            // The list is an argument whose node is built from a recursive call's result, and the text shrinks and grows.
            private static int Mixed(Node? node, string text, int depth)
            {
                if (depth == 0) return Total(node) + text.Length * 1000;
                Churn(depth);
                return Mixed(new Node(node, Total(node) % 97 + depth), text.Substring(1) + depth.ToString(), depth - 1);
            }

            // A struct rebuilt by an initializer whose string's value has branches, as an inlined call's leaves the
            // struct's address on the stack under them until the store.
            private static int Tags(Tagged tagged, Node? kept, int n)
            {
                if (n == 0) return tagged.Count * 31 + tagged.Text.Length + Total(kept);
                Churn(n);
                return Tags(new Tagged { Count = tagged.Count + n, Text = tagged.Text + n.ToString() }, new Node(kept, n), n - 1);
            }

            // string + char concatenates a span over a char local, so the local's address goes into a call and the
            // calls stay, as desktop's optimized code keeps them.
            private static int Letters(string tag, int n) =>
                n == 0 ? tag.Length : Letters(tag.Length > 8 ? tag.Substring(1) + (char)('a' + n % 26) : tag + (char)('a' + n % 26), n - 1);

            // Passes the address of its own local to another method: the calls stay, as desktop's optimized code keeps them.
            private static int Out(int total, int n)
            {
                if (n == 0) return total;
                Read(out var local, n);
                return Out(total + local % 7, n - 1);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Read(out int value, int n) => value = n * 3;

            // Walks a list it is given whole: its one caller passes a node, the call of itself node.Next, null at the end,
            // so what the caller passes does not hold after the loop's first step.
            private static int Count(Node? node, int n) => node is null ? n : Count(node.Next, n + 1);

            // The same instantiation loops; a call to another instantiation stays a call, and that one loops in its own.
            private static int Kind<T>(int n, int seen) =>
                n == 0
                    ? seen * 10 + (typeof(T) == typeof(string) ? 1 : 2)
                    : typeof(T) == typeof(string) ? Kind<T>(n - 1, seen + 1) : Kind<string>(n - 1, seen + 2);

            // Narrow parameters, given values that wrap: each is narrowed where it is passed, as a call narrows it.
            private static int Narrow(byte b, short s, int depth) =>
                depth == 0 ? b * 100_000 + s : Narrow((byte)(b + 200), (short)(s * 300 + b), depth - 1);

            // Passes the address of its own local to itself: as a loop, the next iteration would read the local it then
            // overwrites, so the calls stay, as desktop's optimized code keeps them.
            private static int Ref(ref int value, int n)
            {
                var local = n;
                return n == 0 ? value : Ref(ref local, n - 1);
            }

            // Walks a span over a string only the span holds: each step allocates while the span's reference into the string
            // is live, so a loop keeps it a root.
            private static int Spans(ReadOnlySpan<char> text, Node? kept, int n)
            {
                if (text.IsEmpty || n == 0) return Total(kept) * 3 + text.Length;
                Churn(n);
                return Spans(text.Slice(1), new Node(kept, text[0] + n), n - 1);
            }

            public static int Run(int input)
            {
                if (input >= 1_000_000) return (int)(Sum(input, 0) % 1_000_003);
                var first = new Pair { A = input + 1, Name = "first" };
                var second = new Pair { A = input * 2, Name = "second pair" };
                var point = new Point { X = input * 1000L, Y = 17 };
                return Acker(2, input) + Swap(input, 5, 10 + input) * 3 + Swap(7, input, 3) +
                    Structs(first, second, point, new Box { Inner = point }, input) * 11 + (int)(Sum(input + 100, 0) % 1_000_003) +
                    Narrow((byte)(input * 37), (short)(input * 1001), 5 + input) * 7 + Ref(ref input, input % 4) * 13 + Words("w", null, 5 + input % 7) * 17 +
                    Chain(null, "x", 30 + input * 5) + Mixed(null, "abcdef", 10 + input) * 3 +
                    Tags(new Tagged { Count = input, Text = "tag" }, null, 15 + input) * 5 + Letters("x", 20 + input) * 19 +
                    Out(input, 12 + input) * 23 + Count(new Node(new Node(new Node(null, 1), 2), input), input) * 29 +
                    Kind<object>(3 + input % 3, input) * 31 +
                    Spans((input.ToString() + " spans a string").AsSpan(), null, 10 + input % 5) * 37;
            }
        }
        """;

    // As desktop .NET computes them, in Debug and in Release.
    private static readonly (int Input, int Expected)[] Cases = [(0, 162388930), (1, 149171719), (2, 136128904), (7, 69554653), (40, 169781275)];

    // A million calls deep: Sum(1,000,000) % 1,000,003, as desktop .NET's optimized Release build computes it.
    private const int Deep = 1_000_000;
    private const int DeepExpected = 3;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedTailRecursionElimination.Auto)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedTailRecursionElimination.Disabled)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz, ManagedTailRecursionElimination.Auto)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0, ManagedTailRecursionElimination.Auto)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3, ManagedTailRecursionElimination.Auto)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3, ManagedTailRecursionElimination.Disabled)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O0, ManagedTailRecursionElimination.Auto)]
    public void TailCallsOfItselfLoopAtTheOptimizingLevelsWithDesktopResults(
        WasmTarget target, FinalWasmOptimization optimization, ManagedTailRecursionElimination elimination)
    {
        using var assets = TestAssets.Create();
        var assembly = Assembly(assets, target, optimization, elimination);
        var result = Compile(assembly, assets, target, optimization, elimination);

        var looped = optimization != FinalWasmOptimization.O0 && elimination == ManagedTailRecursionElimination.Auto;
        var functions = Functions(Print(assets, result), assembly, Namespace,
            ["Acker", "Swap", "Structs", "Sum", "Narrow", "Words", "Chain", "Mixed", "Tags", "Ref", "Letters", "Out", "Count", "Kind"]);
        foreach (var name in new[] { "Swap", "Structs", "Sum", "Narrow", "Words", "Chain", "Mixed", "Tags", "Count", "Spans" })
        {
            var calls = functions[name].Sum(static function => function.SelfCalls);
            Assert.True(looped ? calls == 0 : calls > 0, $"{name} calls itself {calls} times.");
        }
        // Ackermann's two tail calls loop; the call whose result is an argument stays.
        Assert.All(functions["Acker"], function => Assert.Equal(looped ? 1 : 3, function.SelfCalls));
        foreach (var name in new[] { "Ref", "Letters", "Out" })
        {
            Assert.All(functions[name], function => Assert.Equal(1, function.SelfCalls));
        }
        // Kind<string> loops; Kind<object>'s call is to another instantiation, so it stays a call.
        var kindOfString = Assert.Single(functions["Kind"], static function => function.Name.EndsWith("<primitive:string>", StringComparison.Ordinal));
        var kindOfObject = Assert.Single(functions["Kind"], static function => function.Name.EndsWith("<primitive:object>", StringComparison.Ordinal));
        Assert.Equal(looped ? 0 : 1, kindOfString.SelfCalls);
        Assert.Equal(0, kindOfObject.SelfCalls);
        Assert.Contains(kindOfString.Name, kindOfObject.Callees);
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // The depth recursion can reach differs between the levels, as between desktop's Debug and optimized Release builds:
    // a million calls deep runs out of stack at O0 and completes as a loop above it.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void OnlyTheOptimizingLevelsCompleteAMillionCallsDeep(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var optimized = Compile(Assembly(assets, target, FinalWasmOptimization.O3, ManagedTailRecursionElimination.Auto), assets,
            target, FinalWasmOptimization.O3, ManagedTailRecursionElimination.Auto);
        var debug = Compile(Assembly(assets, target, FinalWasmOptimization.O0, ManagedTailRecursionElimination.Auto), assets,
            target, FinalWasmOptimization.O0, ManagedTailRecursionElimination.Auto);

        Assert.Equal(DeepExpected,
            ExecuteWithStandardWasiNode(optimized.ApplicationModule, assets.Directory, Deep, target, optimized.StaticDataEnd));
        ExecuteWithStandardWasiNodeExpectingStop(debug.ApplicationModule, assets.Directory, Deep, target, debug.StaticDataEnd);
    }

    // A tail call of itself becomes a loop, and the dead loop rule runs after that on the same body. Rounds' unread sum is
    // a loop the rule removes (DeadLoopCorpusTests' SumUnread); once Rounds' calls loop, it sits inside the loop they
    // became and still goes. Unread and Read count down to zero and sum in their arguments, computing both before
    // storing either; Read's total is its result, so its loop stays, and nothing reads Unread's after its loop, so with
    // the rule on that loop goes. Passed also passes kept on unchanged and returns it: an argument that is its own
    // parameter is not stored again, so the loop writes nothing read after it and goes too. Climb counts up in its one
    // argument, and its loop goes too. The results are desktop .NET's at every level, with the rule on and off.
    private const string LoopedTailSource = """
        namespace LoopedTails;

        public static class EntryPoint
        {
            // Run sets what Unread and Climb return. A constant would make each call's result known and the call one whose
            // result nothing reads, which the dead value rule drops, loop and all (optimization.md).
            private static int s_unreadResult;
            private static int s_climbResult;

            // Each method calls itself, so each stays a function of its own, and none is NoInlining, which keeps its calls.
            private static int Unread(int n, int total) => n == 0 ? s_unreadResult : Unread(n - 1, total + n * 3);

            private static int Read(int n, int total) => n == 0 ? total : Read(n - 1, total + n * 3);

            private static int Passed(int n, int total, int kept) => n == 0 ? kept : Passed(n - 1, total + n * 3, kept);

            private static int Climb(int n) => n >= 1000 ? s_climbResult : Climb(n + 1);

            private static int Rounds(int n, int count, int total)
            {
                var sum = 0;
                for (var i = 0; i < count; i++) sum += i * 3;
                return n == 0 ? total : Rounds(n - 1, count, total + n);
            }

            public static int Run(int input)
            {
                s_unreadResult = input + 7;
                s_climbResult = input + 9;
                return Unread(input + 1000, input) * 1_000_003 + Read(input + 1000, input) +
                    Rounds(input + 20, input + 50, input) * 31 + Climb(input) * 13 + Passed(input + 1000, input, input + 11) * 17;
            }
        }
        """;

    private static int LoopedTailExpected(int input)
    {
        var read = input;
        for (var n = input + 1000; n != 0; n--) read += n * 3;
        var rounds = input;
        for (var n = input + 20; n != 0; n--) rounds += n;
        return (input + 7) * 1_000_003 + read + rounds * 31 + (input + 9) * 13 + (input + 11) * 17;
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void TailCallsLoopAndTheDeadLoopRuleStillRemovesAnUnreadLoopInsideThem(WasmTarget target,
        FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"LoopedTails_{target}_{optimization}", LoopedTailSource);
        var looped = optimization != FinalWasmOptimization.O0;
        var loops = new Dictionary<ManagedDeadLoopDeletion, int>();
        var unread = new Dictionary<(string Name, ManagedDeadLoopDeletion Deletion), int>();
        foreach (var deletion in new[] { ManagedDeadLoopDeletion.Auto, ManagedDeadLoopDeletion.Disabled })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "LoopedTails.EntryPoint", "Run", [],
                Target: target, Optimization: optimization,
                OptimizationOverrides: deletion == ManagedDeadLoopDeletion.Auto ? null : new WasmOptimizationOverrides(DeadLoopDeletion: deletion)));
            foreach (var input in new[] { 0, 5, 77 })
            {
                Assert.Equal(LoopedTailExpected(input),
                    ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
            }
            var functions = Functions(Print(assets, result), assembly, "LoopedTails", ["Unread", "Read", "Rounds", "Climb", "Passed"]);
            foreach (var name in new[] { "Unread", "Read", "Rounds", "Climb", "Passed" })
            {
                Assert.Equal(looped ? 0 : 1, Assert.Single(functions[name]).SelfCalls);
            }
            if (looped) Assert.True(Assert.Single(functions["Read"]).Loops > 0, "Read's loop, whose total is the result, was removed.");
            loops[deletion] = Assert.Single(functions["Rounds"]).Loops;
            foreach (var name in new[] { "Unread", "Climb", "Passed" }) unread[(name, deletion)] = Assert.Single(functions[name]).Loops;
        }
        // Unread's, Climb's and Passed's calls become loops at O1 and above, which the rule removes; at O0 they keep their
        // calls and have no loop.
        foreach (var name in new[] { "Unread", "Climb", "Passed" })
        {
            Assert.Equal(0, unread[(name, ManagedDeadLoopDeletion.Auto)]);
            Assert.Equal(looped ? 1 : 0, unread[(name, ManagedDeadLoopDeletion.Disabled)]);
        }
        // Auto turns the rule on at O1 and above: Rounds keeps only the loop its calls became, where with the rule off its
        // inner loop stays too (twice at O3, which copies it). At O0 nothing loops but the inner loop, which stays.
        if (looped)
        {
            Assert.Equal(1, loops[ManagedDeadLoopDeletion.Auto]);
            Assert.True(loops[ManagedDeadLoopDeletion.Disabled] > 1, "Rounds' inner loop is gone with the rule off.");
        }
        else
        {
            Assert.Equal(1, loops[ManagedDeadLoopDeletion.Auto]);
            Assert.Equal(1, loops[ManagedDeadLoopDeletion.Disabled]);
        }
    }

    // PackedSimd's stand-ins call themselves for the compiler to make each call the instruction; a sbyte Min or Max has
    // no [Intrinsic] of its own (its class has). Reached through delegates the compiler cannot resolve, their bodies are
    // compiled, and each keeps its instruction rather than becoming a loop that never ends.
    private const string StandInSource = """
        using System;
        using System.Runtime.Intrinsics;
        using System.Runtime.Intrinsics.Wasm;

        namespace StandIns;

        public static class EntryPoint
        {
            private static readonly Func<Vector128<sbyte>, Vector128<sbyte>, Vector128<sbyte>>[] Operations =
                [PackedSimd.Min, PackedSimd.Max];

            public static int Run(int input)
            {
                var left = Vector128.Create((sbyte)(input - 3), 5, -7, 9, -11, 13, -15, 17, 1, -2, 3, -4, 5, -6, 7, -8);
                var right = Vector128.Create((sbyte)2);
                var low = Operations[(input >> 16) & 1](left, right);
                var high = Operations[1 - ((input >> 16) & 1)](left, right);
                var sum = 0;
                for (var lane = 0; lane < 16; lane++)
                {
                    sum = sum * 3 + low[lane] * 7 + high[lane];
                }
                return sum;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AnIntrinsicStandInReachedThroughADelegateKeepsItsInstruction(
        WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"StandIns_{target}_{optimization}", StandInSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "StandIns.EntryPoint", "Run", [],
            Target: target, Optimization: optimization));
        var printed = Print(assets, result);

        // Checked before running it: a looped stand-in would never return.
        foreach (var (name, instruction) in new[] { ("Min", "i8x16.min_s"), ("Max", "i8x16.max_s") })
        {
            var body = Regex.Match(printed,
                $@"\(func \$System\.Runtime\.Intrinsics\.Wasm\.PackedSimd::{name} (?<body>.*?)(?=\n  \(func |\n  \(type |\z)",
                RegexOptions.Singleline);
            Assert.True(body.Success, $"PackedSimd.{name}'s body was not compiled.");
            Assert.Contains(instruction, body.Groups["body"].Value, StringComparison.Ordinal);
            Assert.DoesNotContain("loop", body.Groups["body"].Value, StringComparison.Ordinal);
        }
        foreach (var input in new[] { 0, 4 })
        {
            Assert.Equal(StandInExpected(input),
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static int StandInExpected(int input)
    {
        sbyte[] left = [(sbyte)(input - 3), 5, -7, 9, -11, 13, -15, 17, 1, -2, 3, -4, 5, -6, 7, -8];
        var sum = 0;
        foreach (var lane in left)
        {
            sum = sum * 3 + Math.Min(lane, (sbyte)2) * 7 + Math.Max(lane, (sbyte)2);
        }
        return sum;
    }

    private static string Assembly(TestAssets assets, WasmTarget target, FinalWasmOptimization optimization,
        ManagedTailRecursionElimination elimination) =>
        assets.CompileOptimizedSource($"SelfTailCalls_{target}_{optimization}_{elimination}", Source);

    private static CompilationResult Compile(string assembly, TestAssets assets, WasmTarget target,
        FinalWasmOptimization optimization, ManagedTailRecursionElimination elimination)
    {
        return NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], $"{Namespace}.EntryPoint", "Run", [],
            Target: target, Optimization: optimization,
            OptimizationOverrides: elimination == ManagedTailRecursionElimination.Auto
                ? null
                : new WasmOptimizationOverrides(TailRecursionElimination: elimination)));
    }

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    // Each EntryPoint method's functions, by the method's name: its own, each instantiation and each copy made for a
    // value its callers pass (named by its token, then its type arguments or the value), with how many calls of itself
    // each makes, the functions it calls and how many loops it holds.
    private static ILookup<string, (string Name, int SelfCalls, string[] Callees, int Loops)> Functions(string printed, string assembly,
        string fixtureNamespace, string[] expected)
    {
        using var stream = File.OpenRead(assembly);
        using var reader = new PEReader(stream);
        var metadata = reader.GetMetadataReader();
        var tokens = metadata.MethodDefinitions.ToDictionary(
            static handle => $"0x{MetadataTokens.GetToken(handle):x8}",
            handle => metadata.GetString(metadata.GetMethodDefinition(handle).Name));
        var entryPoint = $"{fixtureNamespace}.EntryPoint::";
        var functions = Regex.Matches(printed,
                $@"\(func \$""?(?<name>[^\s""]*{Regex.Escape(entryPoint)}(?<method>\w+)(<[^""\[]*>)?(\[[^""]*\])?)""?(?<body>.*?)(?=\n  \(func |\n  \(type |\z)",
                RegexOptions.Singleline)
            .Select(match => (
                Method: tokens.GetValueOrDefault(match.Groups["method"].Value, match.Groups["method"].Value),
                Name: match.Groups["name"].Value,
                SelfCalls: Regex.Count(match.Groups["body"].Value, $@"call \$""?{Regex.Escape(match.Groups["name"].Value)}""?(?=[\s)])"),
                Callees: Regex.Matches(match.Groups["body"].Value, @"call \$(""(?<callee>[^""]*)""|(?<callee>[^\s)]+))")
                    .Select(static call => call.Groups["callee"].Value).ToArray(),
                Loops: Regex.Count(match.Groups["body"].Value, @"^\s*\(?loop\b", RegexOptions.Multiline)))
            .ToList();
        foreach (var name in expected)
        {
            Assert.True(functions.Any(function => function.Method == name), $"{name} was not emitted.");
        }
        return functions.ToLookup(static function => function.Method,
            static function => (function.Name, function.SelfCalls, function.Callees, function.Loops));
    }
}
