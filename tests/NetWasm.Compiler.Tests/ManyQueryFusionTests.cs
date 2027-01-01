// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Methods with many queries, whose objects are fused several queries together.
public sealed class ManyQueryFusionTests
{
    private static readonly string[] Everyday =
    [
        "foreach (var x in list.Where(x => x > {0}).Select(x => x * 2)) sum += x;",
        "sum += list.Where(x => x % 3 == {0}).Sum();",
        "if (list.Any(x => x == {0})) sum++;",
        "foreach (var x in array.Skip({0}).Take(5)) sum += x;",
        "sum += list.Select(x => x + {0}).Where(x => x > 2).FirstOrDefault();",
    ];

    // Four times the queries, so four times the instructions rules look at while the method is optimized, and what is the
    // same for every method. One at a time each would be fused in a method with all the others. Those whose object the
    // program keeps are found out together too, among others and by themselves.
    [Theory]
    [InlineData("every query fuses", 0)]
    [InlineData("every other one stays", 2)]
    [InlineData("every one stays", 1)]
    public void TheWorkGrowsWithTheQueries(string which, int keptOneIn)
    {
        string[] queries = keptOneIn switch
        {
            0 => Everyday,
            1 => ["sum += Keep(array.Where(x => x > {0}));"],
            _ => ["sum += list.Where(x => x < {0}).Sum();", "sum += Keep(array.Where(x => x > {0}));"],
        };
        var (eight, thirtyTwo) = (Compile(8, queries), Compile(32, queries));
        TestContext.Current.TestOutputHelper?.WriteLine($"WORK {which} {eight.Work} {thirtyTwo.Work}");

        Assert.Equal(keptOneIn == 0 ? (0, 0) : (8 / keptOneIn, 32 / keptOneIn), (QueryObjects(eight.Program), QueryObjects(thirtyTwo.Program)));
        Assert.True(thirtyTwo.Work < 5 * eight.Work, $"{which}: 8 queries {eight.Work} instructions, 32 queries {thirtyTwo.Work}");
    }

    // An object that stays is not held against the queries fused with it, nor does one that goes hide it: made in one
    // statement and read in another, or read twice; two in one statement; and beside one the program keeps.
    [Theory]
    [InlineData(0, "var q{0} = list.Where(x => x > {0}); sum++; foreach (var x in q{0}) sum += x;")]
    [InlineData(0, "var q{0} = list.Where(x => x > {0}); foreach (var x in q{0}) sum += x; foreach (var x in q{0}) sum -= x * 2;")]
    [InlineData(0, "sum += list.Where(x => x > {0}).Count() + array.Select(x => x + {0}).Sum();")]
    [InlineData(0, "sum += list.Count(x => x > {0}) + array.Count(x => x > {0});")]
    [InlineData(1, "Kept = list.Where(x => x > {0}); sum += list.Where(x => x < {0}).Sum();")]
    [InlineData(1, "sum += list.Where(x => x < {0}).Sum() + Keep(array.Where(x => x > {0}));")]
    [InlineData(1, "var q{0} = list.Where(x => x > {0}); sum++; foreach (var x in q{0}) sum += x; Kept = array.Where(x => x == {0});")]
    public void AsManyObjectsStayAsWithOneStatementAlone(int alone, string query) =>
        Assert.Equal((alone, 4 * alone), (QueryObjects(Compile(1, query).Program), QueryObjects(Compile(4, query).Program)));

    // The second call makes its iterator only once it knows which one it is given, so what one attempt left is tried again after
    // the attempt that fused the first.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void APageOfAFilteredListLeavesNoObjectOfTheQuery(FinalWasmOptimization optimization) => Assert.Equal(0, QueryObjects(
        Compile(1, optimization, "sum += list.Where(x => x > {0}).Skip(1).Take(2).ToList().Count;").Program));

    // The two iterators read one another, each with states of its own. Where they get no straight paths, an object stays.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALoopOverAPageOfAFilteredListLeavesNoObjectOfTheQuery(FinalWasmOptimization optimization) => Assert.Equal(0, QueryObjects(
        Compile(1, optimization, "foreach (var x in list.Where(x => x > {0}).Skip(1).Take(2)) sum += x;").Program));

    // An iterator that loops over another one it asks for in its protected block, whose handler disposes it.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, "SkipLast")]
    [InlineData(FinalWasmOptimization.O3, "TakeLast")]
    [InlineData(FinalWasmOptimization.O1, "SkipLast")]
    [InlineData(FinalWasmOptimization.O1, "TakeLast")]
    public void ALoopOverTheEndOfAListLeavesNoObjectOfTheQuery(FinalWasmOptimization optimization, string query) => Assert.Equal(0, QueryObjects(
        Compile(1, optimization, "foreach (var x in list." + query + "(2)) sum += x;").Program));

    private static (ReachableProgram Program, long Work) Compile(int count, params string[] queries) =>
        Compile(count, FinalWasmOptimization.O3, queries);

    private static (ReachableProgram Program, long Work) Compile(int count, FinalWasmOptimization optimization, params string[] queries)
    {
        using var assets = TestAssets.Create();
        var statements = Enumerable.Range(0, count).Select(index => string.Format(CultureInfo.InvariantCulture, queries[index % queries.Length], index));
        var assembly = assets.CompileOptimizedSource("Fixture", $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            public static class EntryPoint
            {
                private static IEnumerable<int> Kept;

                public static int Run(int input) => Queries(new List<int> { input, 2, 3 }, new int[] { input, 5 }) + (Kept is null ? 0 : 1);

                private static int Keep(IEnumerable<int> query)
                {
                    Kept = query;
                    return 1;
                }

                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static int Queries(List<int> list, int[] array)
                {
                    var sum = 0;
                    {{string.Join("\n        ", statements)}}
                    return sum;
                }
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            ReferencePaths = [.. TestAssets.WithFrameworkReferences(assembly, [assets.CoreLib])],
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };
        var services = new ServiceCollection().AddNetWasmCompiler();
        var optimizers = services.Last(static service => service.ServiceType == typeof(IManagedMethodOptimizerFactory));
        var work = new CountedWork("Queries");
        services.AddSingleton(provider => CountedOptimizerFactory.Around(
            (IManagedMethodOptimizerFactory)ActivatorUtilities.CreateInstance(provider, optimizers.ImplementationType!), work));
        using var provider = services.BuildServiceProvider();
        return (NetWasmCompiler.Compile(provider, options).Program!, work.Instructions);
    }

    // How many instructions of the method, and of the copies made of it, make an object of System.Linq's or call for one.
    private static int QueryObjects(ReachableProgram program)
    {
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values).Where(static body => body.Method.Definition.Name == "Queries").ToArray();
        Assert.NotEmpty(bodies);
        return bodies.Max(static body => body.Body.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var called } &&
            (instruction.Operation == CilOperation.NewObject || called.Signature.ReturnType == CliValueKind.ManagedReference) &&
            called.DeclaringType.CanonicalName.Contains("System.Linq.Enumerable", StringComparison.Ordinal)));
    }
}

// The instructions of one method's bodies that go through the rules around it.
internal sealed class CountedWork(string method)
{
    private long _instructions;

    public long Instructions => _instructions;

    public IMethodSpecializer Around(IMethodSpecializer rules) => new Counted(rules, body =>
    {
        if (body.Method.Name == method) Interlocked.Add(ref _instructions, body.NonNopInstructionCount);
    });

    private sealed class Counted(IMethodSpecializer rules, Action<CilMethodBody> count) : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            count(body);
            return rules.Rewrite(body);
        }
    }
}

// The compiler's optimizer factory, with the rules it is given counted.
public class CountedOptimizerFactory : DispatchProxy
{
    private IManagedMethodOptimizerFactory _inner = null!;
    private CountedWork _work = null!;

    internal static IManagedMethodOptimizerFactory Around(IManagedMethodOptimizerFactory inner, CountedWork work)
    {
        var proxy = Create<IManagedMethodOptimizerFactory, CountedOptimizerFactory>();
        ((CountedOptimizerFactory)(object)proxy)._inner = inner;
        ((CountedOptimizerFactory)(object)proxy)._work = work;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod!.Invoke(
        _inner, BindingFlags.DoNotWrapExceptions, null, [.. args!.Select(argument => argument is IMethodSpecializer rules ? _work.Around(rules) : argument)], null);
}
