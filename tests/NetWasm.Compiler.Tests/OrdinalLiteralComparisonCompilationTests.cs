// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// An ordinal comparison with a literal of at most 16 chars answers as desktop .NET does at every level, for null, empty,
// equal, longer and shorter strings and ones that differ only in their first or last char: ==, !=, string.Equals,
// Equals and Equals, StartsWith and EndsWith with StringComparison.Ordinal, the literal on the left where equality
// allows it, a null string throwing NullReferenceException where the call is on it. Each such comparison calls none of
// string's own; a 17-char literal and a literal compared with a call's result keep theirs, and the call runs once.
public sealed class OrdinalLiteralComparisonCompilationTests
{
    private static readonly string[] Literals =
    [
        "", "a", "ab", "abc", "abcd", "abcde", "abcdefg", "abcdefgh", "abcdefghi", "abcdefghijklmnop", "abcdefghijklmnopq",
        "é€", "😀x", "\ud83d",
    ];

    // Each form's C# with LIT for the literal and v for the string, and what desktop .NET answers (Equals without a
    // StringComparison is ordinal).
    private static readonly (string Source, Func<string?, string, bool> Desktop)[] Forms =
    [
        ("v == LIT", static (v, l) => v == l),
        ("v != LIT", static (v, l) => v != l),
        ("LIT == v", static (v, l) => l == v),
        ("string.Equals(v, LIT)", static (v, l) => string.Equals(v, l, StringComparison.Ordinal)),
        ("string.Equals(v, LIT, StringComparison.Ordinal)", static (v, l) => string.Equals(v, l, StringComparison.Ordinal)),
        ("string.Equals(LIT, v, StringComparison.Ordinal)", static (v, l) => string.Equals(l, v, StringComparison.Ordinal)),
        ("v!.Equals(LIT)", static (v, l) => v!.Equals(l, StringComparison.Ordinal)),
        ("v!.Equals(LIT, StringComparison.Ordinal)", static (v, l) => v!.Equals(l, StringComparison.Ordinal)),
        ("LIT.Equals(v)", static (v, l) => l.Equals(v, StringComparison.Ordinal)),
        ("v!.StartsWith(LIT, StringComparison.Ordinal)", static (v, l) => v!.StartsWith(l, StringComparison.Ordinal)),
        ("v!.EndsWith(LIT, StringComparison.Ordinal)", static (v, l) => v!.EndsWith(l, StringComparison.Ordinal)),
    ];

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ComparesAsDesktopDoesAndCallsNoStringComparison(FinalWasmOptimization optimization)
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
                    $"[MethodImpl(MethodImplOptions.NoInlining)] public static bool C{literal}_{form}(string? v) => {expression};");
                foreach (var input in Inputs(Literals[literal]))
                {
                    count++;
                    checks.AppendLine(CultureInfo.InvariantCulture,
                        $"if (Code(C{literal}_{form}, Make({Quote(input)})) != {Desktop(Forms[form].Desktop, input, Literals[literal])}) return -{count};");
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
        var fatChecks = string.Concat(Inputs("abc").Concat(Inputs("abcdefghijklmnop")).Select((input, index) =>
            $"if (Fat(Make({Quote(input)})) != {Fat(input)}) return {-200000 - index};\n"));
        var source = $$"""
            using System;
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Reads;

                {{methods}}

                {{FatSource}}

                // Compared with a call's result, the literal stays where it is, and the call runs once.
                [MethodImpl(MethodImplOptions.NoInlining)] public static bool Called(string? v) => "abc" == Read(v);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string? Read(string? v)
                {
                    Reads++;
                    return v;
                }

                // A copy of the string, so no comparison sees the literal's own object.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string? Make(string? value) => value is null ? null : new string(value.AsSpan());

                private static int Code(Func<string?, bool> compare, string? value)
                {
                    try
                    {
                        return compare(value) ? 1 : 0;
                    }
                    catch (NullReferenceException)
                    {
                        return 2;
                    }
                }

                public static int Run(int input)
                {
                    {{run}}
                    if (!Called(Make("abc")) || Called(Make("abd")) || Called(null) || Reads != 3) return -100000;
                    {{fatChecks}}
                    return {{count}};
                }
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("OrdinalLiteralComparison", source);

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

    // A method with locals has a fat header, whose maxstack is the depth its IL reaches, not a tiny header's eight: the
    // comparisons' arguments raise it. Fat below is the same method, run on desktop.
    private const string FatSource = """
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Fat(string? v)
        {
            var result = 0;
            if (v == "a") result |= 1;
            if (string.Equals(v, "abcdefghijklmnop", StringComparison.Ordinal)) result |= 2;
            if ("abc" != v) result |= 4;
            if (v is not null && v.EndsWith("bc", StringComparison.Ordinal)) result |= 8;
            return result;
        }
        """;

    private static int Fat(string? v)
    {
        var result = 0;
        if (v == "a") result |= 1;
        if (string.Equals(v, "abcdefghijklmnop", StringComparison.Ordinal)) result |= 2;
        if ("abc" != v) result |= 4;
        if (v is not null && v.EndsWith("bc", StringComparison.Ordinal)) result |= 8;
        return result;
    }

    // Null, empty, the literal, the literal with its first or last char changed, and longer and shorter strings.
    private static IEnumerable<string?> Inputs(string literal)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        string?[] candidates =
        [
            null, "", literal, literal + "z", "z" + literal,
            literal.Length == 0 ? "z" : "z" + literal[1..],
            literal.Length == 0 ? "zz" : literal[..^1] + "z",
            literal.Length == 0 ? "zzz" : literal[..^1],
        ];
        foreach (var candidate in candidates)
        {
            if (candidate is null || seen.Add(candidate))
            {
                yield return candidate;
            }
        }
    }

    private static int Desktop(Func<string?, string, bool> compare, string? input, string literal)
    {
        try
        {
            return compare(input, literal) ? 1 : 0;
        }
        catch (NullReferenceException)
        {
            return 2;
        }
    }

    // Whether the body calls one of string's comparisons, or the span comparison they share once inlined.
    private static bool ComparesThroughTheLibrary(CilMethodBody body) => body.Instructions.Any(static instruction =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
        instruction.Operand is CilOperand.MethodInstance { Value: var method } &&
        (method.DeclaringType.CanonicalName == "primitive:string" &&
            method.Definition.Name is "op_Equality" or "op_Inequality" or "Equals" or "StartsWith" or "EndsWith" ||
            method.Definition.Name == "SequenceEqual"));

    // A C# literal for the string, every char escaped.
    private static string Quote(string? value) => value is null
        ? "null"
        : "\"" + string.Concat(value.Select(static c => $"\\u{(int)c:x4}")) + "\"";
}
