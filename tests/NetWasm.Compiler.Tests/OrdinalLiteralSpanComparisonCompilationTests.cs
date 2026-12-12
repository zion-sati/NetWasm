// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// An ordinal comparison of a span of chars with a literal of at most 16 chars answers as desktop .NET does at every
// level, for empty, equal, longer and shorter spans and ones that differ only in their first or last char:
// SequenceEqual, a constant pattern, StartsWith and EndsWith, and Equals, StartsWith and EndsWith with
// StringComparison.Ordinal, the literal on the left where equality allows it, a Span<char> converted first, and a span
// switch. Each such comparison calls none of MemoryExtensions' own; a 17-char literal and a literal compared with a
// call's result keep theirs, and the call runs once.
public sealed class OrdinalLiteralSpanComparisonCompilationTests
{
    private static readonly string[] Literals =
    [
        "", "a", "ab", "abc", "abcd", "abcde", "abcdefg", "abcdefgh", "abcdefghi", "abcdefghijklmnop", "abcdefghijklmnopq",
        "é€", "😀x", "\ud83d",
    ];

    // Each form's C# with LIT for the literal and v for the span, and what desktop .NET answers for the span of a string.
    private static readonly (string Source, Func<string, string, bool> Desktop)[] Forms =
    [
        ("v.SequenceEqual(LIT)", static (v, l) => v.AsSpan().SequenceEqual(l)),
        ("v is LIT", static (v, l) => v.AsSpan().SequenceEqual(l)),
        ("LIT.AsSpan().SequenceEqual(v)", static (v, l) => l.AsSpan().SequenceEqual(v)),
        ("v.StartsWith(LIT)", static (v, l) => v.AsSpan().StartsWith(l)),
        ("v.EndsWith(LIT)", static (v, l) => v.AsSpan().EndsWith(l)),
        ("v.Equals(LIT, StringComparison.Ordinal)", static (v, l) => v.AsSpan().Equals(l, StringComparison.Ordinal)),
        ("v.StartsWith(LIT, StringComparison.Ordinal)", static (v, l) => v.AsSpan().StartsWith(l, StringComparison.Ordinal)),
        ("v.EndsWith(LIT, StringComparison.Ordinal)", static (v, l) => v.AsSpan().EndsWith(l, StringComparison.Ordinal)),
        ("((Span<char>)v.ToArray()).SequenceEqual(LIT)", static (v, l) => v.AsSpan().SequenceEqual(l)),
    ];

    private static readonly string[] Words = ["alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta", "alphb", "et"];

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ComparesAsDesktopDoesAndCallsNoSpanComparison(FinalWasmOptimization optimization)
    {
        var methods = new StringBuilder();
        var count = 0;
        for (var literal = 0; literal < Literals.Length; literal++)
        {
            // One method of checks for each literal, so no method grows past what a test program usually holds.
            var checks = new StringBuilder();
            for (var form = 0; form < Forms.Length; form++)
            {
                var expression = Forms[form].Source.Replace("LIT", Quote(Literals[literal]), StringComparison.Ordinal);
                methods.AppendLine(CultureInfo.InvariantCulture,
                    $"[MethodImpl(MethodImplOptions.NoInlining)] public static bool C{literal}_{form}(ReadOnlySpan<char> v) => {expression};");
                foreach (var input in Inputs(Literals[literal]))
                {
                    count++;
                    var expected = Forms[form].Desktop(input, Literals[literal]) ? 1 : 0;
                    checks.AppendLine(CultureInfo.InvariantCulture,
                        $"if (Code(C{literal}_{form}, Make({Quote(input)})) != {expected}) return -{count};");
                }
            }
            methods.AppendLine(CultureInfo.InvariantCulture, $$"""
                private static int Checks{{literal}}()
                {
                    {{checks}}
                    return 0;
                }
                """);
        }
        var run = string.Concat(Enumerable.Range(0, Literals.Length).Select(static literal =>
            $"if (Checks{literal}() is var failed{literal} and < 0) return failed{literal};\n"));
        var fatChecks = string.Concat(Inputs("abc").Concat(Inputs("abcdefghijklmnop")).Concat(Words).Select((input, index) =>
            $"if (Fat(Make({Quote(input)})) != {Fat(input)}) return {-200000 - index};\n"));
        var source = $$"""
            using System;
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Reads;

                public delegate bool Compare(ReadOnlySpan<char> v);

                {{methods}}

                {{FatSource}}

                // Compared with a call's result, the literal stays where it is, and the call runs once.
                [MethodImpl(MethodImplOptions.NoInlining)] public static bool Called(string v) => "abc".AsSpan().SequenceEqual(Read(v));

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static ReadOnlySpan<char> Read(string v)
                {
                    Reads++;
                    return v;
                }

                // A copy of the string, so no comparison sees the literal's own chars.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string Make(string value) => new(value.AsSpan());

                private static int Code(Compare compare, string value) => compare(value.AsSpan()) ? 1 : 0;

                public static int Run(int input)
                {
                    {{run}}
                    if (!Called(Make("abc")) || Called(Make("abd")) || Called(Make("")) || Reads != 3) return -100000;
                    {{fatChecks}}
                    return {{count}};
                }
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("OrdinalLiteralSpanComparison", source);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization));

        var compared = compilation.Program.Methods.Values.Where(static method =>
            method.Method.Definition.Name.StartsWith('C') && method.Method.Definition.Name.Contains('_')).ToArray();
        Assert.Equal(Literals.Length * Forms.Length, compared.Length);
        foreach (var method in compared)
        {
            var literal = int.Parse(method.Method.Definition.Name[1..method.Method.Definition.Name.IndexOf('_')],
                CultureInfo.InvariantCulture);
            Assert.Equal(Literals[literal].Length > 16, ComparesThroughTheLibrary(method.Body));
        }
        Assert.False(ComparesThroughTheLibrary(
            Assert.Single(compilation.Program.Methods.Values, static method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Fat").Body));
        Assert.True(ComparesThroughTheLibrary(
            Assert.Single(compilation.Program.Methods.Values, static method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Called").Body));
        Assert.Equal(count, ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32,
            compilation.StaticDataEnd));
    }

    // A method with locals has a fat header, whose maxstack is the depth its IL reaches: the comparisons' arguments raise
    // it. A span switch compares each case's literal after a test of the length and a char. Fat below is the same
    // method, run on desktop.
    private const string FatSource = """
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Fat(ReadOnlySpan<char> v)
        {
            var result = 0;
            if (v.SequenceEqual("a")) result |= 1;
            if (v.Equals("abcdefghijklmnop", StringComparison.Ordinal)) result |= 2;
            if ("abc".AsSpan().SequenceEqual(v)) result |= 4;
            if (v.EndsWith("bc")) result |= 8;
            result |= v switch
            {
                "alpha" => 16, "beta" => 32, "gamma" => 48, "delta" => 64, "epsilon" => 80, "zeta" => 96, "eta" => 112, _ => 0,
            };
            return result;
        }
        """;

    private static int Fat(ReadOnlySpan<char> v)
    {
        var result = 0;
        if (v.SequenceEqual("a")) result |= 1;
        if (v.Equals("abcdefghijklmnop", StringComparison.Ordinal)) result |= 2;
        if ("abc".AsSpan().SequenceEqual(v)) result |= 4;
        if (v.EndsWith("bc")) result |= 8;
        result |= v switch
        {
            "alpha" => 16,
            "beta" => 32,
            "gamma" => 48,
            "delta" => 64,
            "epsilon" => 80,
            "zeta" => 96,
            "eta" => 112,
            _ => 0,
        };
        return result;
    }

    // Empty, the literal, the literal with its first or last char changed, and longer and shorter spans.
    private static IEnumerable<string> Inputs(string literal)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        string[] candidates =
        [
            "", literal, literal + "z", "z" + literal,
            literal.Length == 0 ? "z" : "z" + literal[1..],
            literal.Length == 0 ? "zz" : literal[..^1] + "z",
            literal.Length == 0 ? "zzz" : literal[..^1],
        ];
        return candidates.Where(seen.Add);
    }

    // Whether the body calls one of MemoryExtensions' comparisons, or the span helper they share once inlined.
    private static bool ComparesThroughTheLibrary(CilMethodBody body) => body.Instructions.Any(static instruction =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
        instruction.Operand is CilOperand.MethodInstance { Value: var method } &&
        method.Definition.Name is "SequenceEqual" or "StartsWith" or "EndsWith" or "Equals" or "EqualsOrdinal" &&
        method.DeclaringType.FullName is "System.MemoryExtensions" or "System.SpanHelpers");

    // A C# literal for the string, every char escaped.
    private static string Quote(string value) => "\"" + string.Concat(value.Select(static c => $"\\u{(int)c:x4}")) + "\"";
}
