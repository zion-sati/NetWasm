// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.ConstantRegexes;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// A constant pattern compiled at build time behaves exactly as the same `new Regex` or static call does on desktop .NET.
public sealed class ConstantRegexTests
{
    // Each level that has the step, both address sizes and both kinds of CIL.
    public static TheoryData<FinalWasmOptimization, WasmTarget, string> Compiles => new()
    {
        { FinalWasmOptimization.O1, WasmTarget.Wasm64, "Debug" },
        { FinalWasmOptimization.O3, WasmTarget.Wasm32, "Release" },
        { FinalWasmOptimization.Oz, WasmTarget.Wasm32, "Release" },
        { FinalWasmOptimization.Oz, WasmTarget.Wasm64, "Release" },
    };

    // The generator's contract patterns, each written as `new Regex` instead: a case is -1 where the compiled regex reports
    // something else than the interpreter, which its comparison builds from a pattern that is not a constant.
    [Theory]
    [MemberData(nameof(Compiles))]
    public void EveryContractPatternMatchesDotNet(FinalWasmOptimization optimization, WasmTarget target, string profile) =>
        AssertMatchesDotNet(ContractFixture() with { Optimization = optimization }, target, profile, expectedCalls: 43);

    [Theory]
    [MemberData(nameof(Compiles))]
    public void ObjectsArgumentsAndFailuresMatchDotNet(FinalWasmOptimization optimization, WasmTarget target, string profile) =>
        AssertMatchesDotNet(BehaviorFixture() with { Optimization = optimization }, target, profile, expectedCalls: 43);

    // The build step reads the program's and its packages' assemblies, not the framework's. A constant pattern in the framework
    // would keep the parser and the interpreter in every program that reaches it: it belongs in [GeneratedRegex] instead.
    [Fact]
    public void NoFrameworkAssemblyMakesARegexFromAConstantPattern()
    {
        var assemblies = TestAssets.FrameworkAssemblies(TestAssets.FindRepositoryRoot());

        Assert.NotEmpty(assemblies);
        Assert.Empty(assemblies.SelectMany(assembly => ConstantRegexFactory.Calls().Read(assembly)
            .Select(call => $"{Path.GetFileName(assembly)}: {call.Declaration.Pattern}")));
    }

    private static void AssertMatchesDotNet(CorpusFixture fixture, WasmTarget target, string profileName, int expectedCalls)
    {
        using var services = CorrectnessTestAssets.CreateServices();
        using var step = new ConstantRegexStep();
        var directory = Directory.CreateTempSubdirectory("netwasm-constant-regex-").FullName;
        try
        {
            var compiled = services.GetRequiredService<IRoslynCorpusCompiler>()
                .Compile(fixture, Enum.Parse<CilProfile>(profileName), directory);
            var expected = services.GetRequiredService<IDesktopOracleRunner>().Run(compiled, TestContext.Current.CancellationToken);
            var execution = services.GetRequiredService<INetWasmOracleRunner>()
                .CompileAndRun(step.Apply(compiled, expectedCalls), target, TestContext.Current.CancellationToken);

            Assert.True(execution.Executed);
            Assert.All(expected, observation => Assert.True(observation.Value is { Kind: OracleObservationKind.Value, Value: >= 0 },
                $"desktop input {observation.Key}: {observation.Value}"));
            Assert.Equal(
                expected.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value.Value}"),
                execution.Observations.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value.Value}{pair.Value.ExceptionType}"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static CorpusFixture ContractFixture()
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var root = services.GetRequiredService<CompilerCorrectnessEnvironment>().RepositoryRoot;
        var source = File.ReadAllText(Path.Combine(root,
            "tests/end-to-end/regex-source-generation-contracts/SourceGenerationContractsFixture.cs"));
        // [GeneratedRegex(arguments)] internal static partial Regex Name { get; } -> internal static Regex Name => new Regex(arguments);
        var constructed = Regex.Replace(source,
            """\[GeneratedRegex\((?<arguments>.+)\)\]\s+internal static partial Regex (?<name>\w+) \{ get; \}""",
            "internal static Regex ${name} => new Regex(${arguments});")
            .Replace("matchTimeoutMilliseconds: 50", "TimeSpan.FromMilliseconds(50)", StringComparison.Ordinal);
        Assert.Equal(43, Regex.Count(constructed, "=> new Regex\\("));
        return Fixture("ConstantRegexContracts", "NetWasm.Tests.RegexSourceGeneration.ContractsFixture",
            "using System;\nusing System.Collections.Generic;\n" + constructed, 43);
    }

    private static CorpusFixture Fixture(string name, string fixtureNamespace, string source, int inputs) =>
        new(name, fixtureNamespace, source, [.. Enumerable.Range(0, inputs)])
        {
            ExposesLegacyTrace = false,
            // A match timeout reads the monotonic clock, which a component's world provides.
            RequiresReactor = true,
            SameSourceReason = "Each runtime runs the same calls; NetWasm's go to the code the build step made for their patterns.",
        };

    private static CorpusFixture BehaviorFixture() => Fixture("ConstantRegexBehavior", "NetWasm.Correctness.ConstantRegexBehavior",
        """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Linq;
        using System.Text.RegularExpressions;
        namespace NetWasm.Correctness.ConstantRegexBehavior;

        public sealed class Words : Regex
        {
            public Words() : base("w(or)d") { }
        }

        public static class Holder<T>
        {
            public static readonly Regex Shared = new Regex("s(h)ared");
            public static string Find(string text) => new Regex("(?<n>[0-9]+)" ).Match(text).Groups["n"].Value + (typeof(T) == typeof(int));
        }

        public static class EntryPoint
        {
            private const string Number = "[0-9]+";
            private const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.Multiline;

            public static int Run(int input) => Hash(Case(input));

            private static string Case(int input)
            {
                switch (input)
                {
                    // Every new is an object of its own, of Regex itself.
                    case 0:
                        var made = Enumerable.Range(0, 2).Select(_ => new Regex("a+b")).ToArray();
                        return $"{ReferenceEquals(made[0], made[1])}{made[0].GetType() == typeof(Regex)}{made[0].Equals(made[1])}";
                    // What a regex says about itself is what its arguments said.
                    case 1:
                        return Describe(new Regex("(?<year>[0-9]+)-(x)(?<7>y)?")) + Describe(new Regex("a", RegexOptions.None)) +
                            Describe(new Regex("A(b)", RegexOptions.Compiled)) + Describe(new Regex("A", Loose | RegexOptions.CultureInvariant)) +
                            Describe(new Regex("q", RegexOptions.ECMAScript | RegexOptions.Compiled));
                    // The caller's timeout, whatever it is.
                    case 2:
                        return Describe(new Regex(Number, RegexOptions.None, TimeSpan.FromSeconds(3))) +
                            Describe(new Regex(Number, RegexOptions.None, Regex.InfiniteMatchTimeout)) +
                            Describe(new Regex(Number, RegexOptions.None, TimeSpan.FromTicks(input + 1)));
                    case 3:
                        return Failure(() => new Regex(Number, RegexOptions.None, TimeSpan.Zero)) +
                            Failure(() => new Regex(Number, RegexOptions.None, TimeSpan.FromSeconds(-input))) +
                            Failure(() => Regex.IsMatch("1", Number, RegexOptions.None, TimeSpan.Zero));
                    case 4:
                        return Failure(() => new Regex("^(\\w+\\s?)*$", RegexOptions.None, TimeSpan.FromMilliseconds(40)).IsMatch(new string('a', 60) + "!")) +
                            Failure(() => Regex.Match(new string('b', 60) + "!", "^(\\w+\\s?)*$", RegexOptions.None, TimeSpan.FromMilliseconds(30)));
                    // The patterns and options .NET rejects, still rejected where the program runs them.
                    case 5:
                        return Failure(() => new Regex("(")) + Failure(() => new Regex("[z-a]", RegexOptions.IgnoreCase)) +
                            Failure(() => Regex.IsMatch("a", "a**")) + Failure(() => new Regex("a", (RegexOptions)(-1))) +
                            Failure(() => new Regex("a", RegexOptions.ECMAScript | RegexOptions.RightToLeft)) + Failure(() => new Regex(null));
                    case 6:
                        return new Words().Replace("a word", "<$1>") + (new Words().GetType() == typeof(Words));
                    // The engine the generator has no code for, and a pattern it declines.
                    case 7:
                        return Report(new Regex("a(b|c)+", RegexOptions.NonBacktracking), "xabcb") +
                            Report(new Regex("(?i)(\\w)\\1"), "xAab");
                    case 8:
                        return Holder<int>.Find("x12y") + Holder<string>.Find("x34y") + Holder<int>.Shared.IsMatch("shared") +
                            ReferenceEquals(Holder<int>.Shared, Holder<int>.Shared);
                    case 9:
                        Func<string, string> lambda = text => new Regex("l(a)mbda").Replace(text, "$1");
                        return lambda("a lambda") + string.Join(",", Iterate("i1t22"));
                    // The culture of the thread when the object is made.
                    case 10:
                        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                        return $"{new Regex("I", RegexOptions.IgnoreCase).IsMatch("i")}{new Regex("\u212a", RegexOptions.IgnoreCase).IsMatch("K")}";
                    case 11:
                        return $"{Regex.IsMatch("a1", Number)}{Regex.IsMatch("a1", "A", Loose)}{Regex.IsMatch("a1".AsSpan(), Number)}" +
                            $"{Regex.IsMatch("a1".AsSpan(), "A", Loose)}{Regex.IsMatch("a1", Number, Loose, TimeSpan.FromSeconds(5))}";
                    case 12:
                        return Regex.Match("a12b", Number).Value + Regex.Match("a12b", "B", Loose).Index +
                            Regex.Matches("1 22 333", Number).Count + Regex.Matches("aAa", "a", Loose).Count;
                    case 13:
                        return Regex.Replace("a1b2", Number, "<$0>") + Regex.Replace("aAb", "A", "-", Loose) +
                            Regex.Replace("a1b2", Number, m => (m.Index * 2).ToString()) + Regex.Replace("aAb", "A", m => m.Value + m.Value, Loose);
                    case 14:
                        var pieces = string.Join("|", Regex.Split("a1b22c", Number)) + Regex.Count("a1b22c", Number);
                        foreach (var match in Regex.EnumerateMatches("a1b22c", Number)) pieces += $"{match.Index}:{match.Length} ";
                        foreach (var range in Regex.EnumerateSplits("a1b22c", Number)) pieces += range.ToString();
                        return pieces;
                    case 15:
                        return Failure(() => Regex.IsMatch(null, Number)) + Failure(() => Regex.Replace("1", Number, (string)null)) +
                            Failure(() => Regex.Replace("1", Number, (MatchEvaluator)null)) + Failure(() => new Regex(Number).Match(null)) +
                            Failure(() => Regex.Split(null, Number));
                    // The static methods' cache is not something a program can see through a result.
                    case 16:
                        var size = Regex.CacheSize;
                        Regex.CacheSize = 0;
                        var found = Regex.Match("k9", Number).Value;
                        Regex.CacheSize = size;
                        return found + size + Regex.CacheSize;
                    // A pattern chosen at run time, from constants, stays one.
                    case 17:
                        return new Regex(input > 100 ? "a" : "b").Replace("abc", "-") + new Regex(string.Concat("a", input.ToString())).IsMatch("a17");
                    default:
                        return new Regex("s", input == 18 ? RegexOptions.IgnoreCase : RegexOptions.None).IsMatch("S").ToString();
                }
            }

            private static IEnumerable<string> Iterate(string text)
            {
                foreach (Match match in new Regex("[0-9]+").Matches(text)) yield return match.Value;
            }

            private static string Describe(Regex regex) =>
                $"{regex}/{(int)regex.Options}/{regex.MatchTimeout.Ticks}/{regex.RightToLeft}/{string.Join(",", regex.GetGroupNames())}/" +
                $"{string.Join(",", regex.GetGroupNumbers())}/{regex.GroupNumberFromName("year")}/{regex.GroupNameFromNumber(1)};";

            private static string Report(Regex regex, string text) => $"{regex.Match(text).Value}{regex.Match(text).Index}{(int)regex.Options}";

            private static string Failure(Func<object> action)
            {
                try
                {
                    return "none:" + action();
                }
                catch (RegexParseException failure)
                {
                    return $"{failure.Error}@{failure.Offset};";
                }
                catch (RegexMatchTimeoutException failure)
                {
                    return $"{failure.Pattern}~{failure.MatchTimeout.Ticks}~{failure.Input.Length};";
                }
                catch (ArgumentException failure)
                {
                    return $"{failure is ArgumentNullException}{failure is ArgumentOutOfRangeException}:{failure.ParamName};";
                }
            }

            private static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = unchecked(hash * 31 + character);
                return hash & 0x7fffffff;
            }
        }
        """, 20);
}
