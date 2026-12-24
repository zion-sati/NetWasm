// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A barebones program (-barebones+) has no exceptions: a check that fails traps, and code that throws or handles one
// does not compile. The switch belongs to no optimization level, and which programs compile depends on none.
public sealed class BarebonesCompilationTests
{
    private static readonly FinalWasmOptimization[] Levels =
        [FinalWasmOptimization.O0, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    // Each expression fails its check for the first input and gives the value for the second.
    public static TheoryData<string, string, int, int, int> FailingChecks => new()
    {
        { "Null", "input == 0 ? s_node.Value : input", 0, 5, 5 },
        { "Cast", "(input == 0 ? (Node)s_text : s_node) == null ? 7 : 1", 0, 5, 7 },
        { "Overflow", "checked(input + 2147483647)", 1, -1, 2147483646 },
        { "Multiply", "checked(input * 65536)", 32768, 3, 196608 },
        { "Convert", "checked((byte)input)", 256, 255, 255 },
        { "Divide", "100 / input", 0, 3, 33 },
        { "Remainder", "(-2147483647 - 1) % input", 0, 10, -8 },
    };

    // The library declares no exception type, so a check that needed one would not compile.
    [Theory]
    [MemberData(nameof(FailingChecks))]
    public void AFailedCheckTraps(string name, string expression, int failing, int passing, int expected)
    {
        foreach (var optimization in Levels)
        {
            using var assets = TestAssets.Create();
            var compiled = Compile(assets, $"Barebones{name}", Program(expression), optimization);

            Assert.Equal(expected, Run(assets, compiled, passing));
            AssertTraps(assets, compiled, failing);
        }
    }

    [Fact]
    public void AFailedCheckTrapsOnWasm64()
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesWasm64", Program("100 / input"), FinalWasmOptimization.Oz, WasmTarget.Wasm64);

        Assert.Equal(33, Run(assets, compiled, 3));
        AssertTraps(assets, compiled, 0);
    }

    // The language a barebones program is made of runs the same as it does with exceptions.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheRestOfTheLanguageNeedsNoExceptionType(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesFeatures", MinimalSystemLibraryCompilationTests.Features, optimization);

        Assert.Equal(332, Run(assets, compiled, 7));
    }

    // A static constructor runs once, before the first use of its type, and one that fails ends the program.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AStaticConstructorRunsOnceOrTraps(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesStatics", """
            public static class Counter
            {
                public static int Runs;
                public static int Divisor;
            }

            public static class Table
            {
                public static int Value;
                static Table()
                {
                    Counter.Runs++;
                    Value = 100 / Counter.Divisor + Read();
                }
                public static int Read() => Value;
            }

            public static class Entry
            {
                public static int Run(int input)
                {
                    Counter.Divisor = input;
                    if (input == 1)
                        return Counter.Runs;
                    return Table.Read() + Table.Value + Counter.Runs * 1000;
                }
            }
            """, optimization);

        Assert.Equal(0, Run(assets, compiled, 1));
        Assert.Equal(1050, Run(assets, compiled, 4));
        AssertTraps(assets, compiled, 0);
    }

    // One build names every site, in every method the program reaches: a call that is never made is still code, a generic
    // method's site is named once, and an optimization that would remove or move one changes nothing.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void EveryExceptionConstructIsNamed(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();

        var failure = Assert.Throws<CompilerException>(() => Compile(assets, "BarebonesThrows",
            MinimalSystemLibraryCompilationTests.CheckLibrary + Throws, optimization));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Equal(
        [
            "Entry::Caught: catch",
            "Entry::Caught: catch with a when filter",
            "Entry::Caught: catch",
            "Entry::Caught: throw",
            "Entry::Finally: finally (of a try, using, lock or foreach)",
            "Entry::Generic: throw",
            "Entry::Run: throw",
        ], Sites(failure));
    }

    // What the program never reaches is not compiled, so it is not an error.
    [Fact]
    public void AThrowThatNothingReachesIsNotAnError()
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesUnreached", MinimalSystemLibraryCompilationTests.CheckLibrary + """
            public static class Entry
            {
                public static int Run(int input) => input + 1;
                public static int Unreached() => throw new System.Exception();
            }
            """, FinalWasmOptimization.O0);

        Assert.Equal(8, Run(assets, compiled, 7));
    }

    private const string Throws = """
        public static class Entry
        {
            public static int Run(int input)
            {
                if (input == 12345)
                    throw new System.Exception();
                return Finally(input) + Generic<int>(input) + Generic<long>(input);
            }

            private static int Finally(int input)
            {
                try { input = Caught(input); }
                finally { input++; }
                return input;
            }

            private static int Caught(int input)
            {
                try { return input / 2; }
                catch (System.NullReferenceException) { return 1; }
                catch (System.Exception) when (input > 1) { return 2; }
                catch { throw; }
            }

            private static int Generic<T>(int input)
            {
                if (input == 777)
                    throw new System.Exception();
                return input;
            }
        }
        """;

    private static string Program(string expression) => $$"""
        public class Node { public int Value; }

        public static class Entry
        {
            private static Node s_node;
            private static object s_text = "text";
            public static int Run(int input) => {{expression}};
        }
        """;

    // Each site without its position.
    internal static IEnumerable<string> Sites(CompilerException failure) =>
        failure.Diagnostic.Message[(failure.Diagnostic.Message.IndexOf(" at: ", StringComparison.Ordinal) + 5)..].Split("; ")
            .Select(static site => System.Text.RegularExpressions.Regex.Replace(site, @" \((?:IL_[0-9a-f]{4}|[^():]+:[0-9]+)\)", ""));

    private static int Run(TestAssets assets, CompilationResult compiled, int input) =>
        int.Parse(BarebonesModule.Run(compiled, assets.Directory, input), System.Globalization.CultureInfo.InvariantCulture);

    private static void AssertTraps(TestAssets assets, CompilationResult compiled, int input) =>
        Assert.Equal("trap", BarebonesModule.Run(compiled, assets.Directory, input));

    private static CompilationResult Compile(TestAssets assets, string name, string source, FinalWasmOptimization optimization,
        WasmTarget target = WasmTarget.Wasm32) => BarebonesModule.Compile(
        assets.CompileSourceWithoutCoreLib(name, MinimalSystemLibraryCompilationTests.SystemLibrary + source + BarebonesModule.Exports),
        [], optimization, target);
}
