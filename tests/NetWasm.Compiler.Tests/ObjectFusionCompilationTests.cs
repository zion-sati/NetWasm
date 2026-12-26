// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Objects whose every use can be inlined into the method that makes them.
public sealed class ObjectFusionCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;

        public static class EntryPoint
        {
            public static int Print(int argument)
            {
                var list = new List<int> { 1, 2, 3, 4, 5, 6 };
                Console.WriteLine(WhereCount(list));
                Console.WriteLine(NamedCount(new List<Item> { new Item("a"), new Item("bc") }));
                Console.WriteLine(Doubled(list).Length);
                Console.WriteLine(ChainSum(list));
                Console.WriteLine(Unknown(argument == 0 ? list : new HashSet<int> { 1, 2 }));
                return 0;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int WhereCount(List<int> source)
            {
                var count = 0;
                foreach (var item in source.Where(static item => item % 2 == 0)) count += item;
                return count;
            }

            // A List<T> parameter may hold a class derived from it.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int NamedCount(List<Item> source)
            {
                var count = 0;
                foreach (var item in source.Where(static item => item.Name.Length > 1)) count++;
                return count;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int[] Doubled(List<int> source) => source.Select(static item => item * 2).ToArray();

            // Select asks Where's object for the one that does both.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int ChainSum(List<int> source)
            {
                var sum = 0;
                foreach (var item in source.Where(static item => item % 2 == 0).Select(static item => item * 3)) sum += item;
                return sum;
            }

            // One of the iterators Where has for the kinds of source it knows.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int Unknown(IEnumerable<int> source)
            {
                var count = 0;
                foreach (var item in source.Where(static item => item % 2 == 0)) count += item;
                return count;
            }
        }

        public sealed class Item(string name)
        {
            public string Name { get; } = name;
        }
        """;

    // At every level that optimizes the query is the loop alone: no object of LINQ's is made, nor any operator called that
    // makes one. O0 keeps the calls.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O2, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Os, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void AQueryOverAListKeepsNoIterator(FinalWasmOptimization optimization, bool fuses)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", Source);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] queries = ["WhereCount", "NamedCount", "Doubled", "ChainSum"];
        Assert.All(queries, query => Assert.Equal(!fuses, MakesQuery(program, query)));
        // The list is the object's own, never null, so the loop takes in the call that starts it as well.
        Assert.Equal(!fuses, Bodies(program, "NamedCount").Any(static body => body.Body.Instructions.Any(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "GetEnumerator" })));
        // The predicate is called as the method it is, and inlined.
        Assert.Equal(!fuses, Bodies(program, "NamedCount").Any(static body => body.Body.Instructions.Any(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Invoke" })) || MakesQuery(program, "NamedCount"));
        // Disposing the iterator only resets what is now the method's own, so no finally is left around the loop.
        Assert.Equal(!fuses, Bodies(program, "NamedCount").Any(static body => !body.Body.ExceptionRegions.IsEmpty));
        // The list's enumerator, which the iterator held, runs in place too, as in a foreach over the list itself.
        Assert.Equal(!fuses, queries[..2].Any(query => Bodies(program, query).Any(static body => body.Body.Instructions.Any(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "MoveNext" }))));
        // Its object could be any of several, so the call that makes it stays one.
        Assert.True(MakesQuery(program, "Unknown"));
    }

    // The iterator is made with the range's two ends and the selector. Once its fields are locals nothing reads the object
    // itself, and it goes, so ToList never has to find out which of the iterators it was given.
    [Fact]
    public void AnIteratorMadeOfThreeValuesGoes()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Linq;

            public static class EntryPoint
            {
                public static int Print(int argument)
                {
                    Console.WriteLine(Doubled(argument));
                    return 0;
                }

                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static int Doubled(int added) => Enumerable.Range(0, 20).Select(static item => item * 2).ToList()[added];
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = FinalWasmOptimization.O3,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        Assert.False(MakesQuery(program, "Doubled"));
        Assert.DoesNotContain(program.Methods.Values.Concat(program.ConstructedMethods.Values),
            static body => body.Method.DeclaringType.CanonicalName.Contains("IListSelectIterator", StringComparison.Ordinal));
    }

    // The second Where joins both conditions in a closure over their delegates. The loop calls the conditions themselves, so
    // neither the closure nor the delegate over it is made. The size levels inline no other call that is in no loop, so there
    // the call that makes both goes in only because the objects then go.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AQueryOfTwoConditionsKeepsNoClosure(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Linq;

            public static class EntryPoint
            {
                public static int Print(int argument)
                {
                    Console.WriteLine(TwoConditions(new[] { argument, 4, 9, 12 }));
                    return 0;
                }

                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static int TwoConditions(int[] source) =>
                    source.Where(static item => item > 3).Where(static item => item % 2 == 0).Sum();
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        Assert.False(MakesQuery(program, "TwoConditions"));
        Assert.Equal([], Bodies(program, "TwoConditions").SelectMany(static body => body.Body.Instructions)
            .Select(static instruction => instruction.Operand).OfType<CilOperand.MethodInstance>().Select(static called => called.Value)
            .Where(static called => called.Definition.Name == "Invoke" ||
                called.DeclaringType.CanonicalName.Contains("DisplayClass", StringComparison.Ordinal))
            .Select(static called => called.CanonicalName));
    }

    // Two yields in a loop and three in a row: the loop over each calls neither its MoveNext nor makes its iterator.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Os, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void AnIteratorMethodWithAFewYieldsKeepsNoIterator(FinalWasmOptimization optimization, bool fuses)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Collections.Generic;

            public static class EntryPoint
            {
                public static int Print(int argument)
                {
                    Console.WriteLine(PairSum(new[] { argument, 4, 9 }));
                    Console.WriteLine(FewSum(argument));
                    return 0;
                }

                private static IEnumerable<int> Pairs(int[] values)
                {
                    foreach (var value in values)
                    {
                        yield return value;
                        yield return value + 1;
                    }
                }

                private static IEnumerable<int> Few(int start)
                {
                    yield return start;
                    yield return start * 3;
                    yield return start ^ 5;
                }

                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static int PairSum(int[] values)
                {
                    var sum = 0;
                    foreach (var value in Pairs(values)) sum += value;
                    return sum;
                }

                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static int FewSum(int start)
                {
                    var sum = 0;
                    foreach (var value in Few(start)) sum += value;
                    return sum;
                }
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] loops = ["PairSum", "FewSum"];
        Assert.All(loops, loop => Assert.Equal(fuses, !Bodies(program, loop).SelectMany(static body => body.Body.Instructions).Any(static instruction =>
            instruction.Operation == CilOperation.NewObject ||
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Pairs" or "Few" or "MoveNext" or "GetEnumerator" })));
    }

    private const string FinalizerSource = """
        using System;

        public static class EntryPoint
        {
            public static int Print(int argument)
            {
                Console.WriteLine(PlainSum(argument));
                Console.WriteLine(FinalizedSum(argument));
                Console.WriteLine(PlainMadeSum(argument));
                Console.WriteLine(FinalizedMadeSum(argument));
                return 0;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int PlainSum(int argument)
            {
                var sum = new Plain(argument);
                for (var end = 10; end < 20; end++) sum.AddTo(end);
                return sum.Total;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int FinalizedSum(int argument)
            {
                var sum = new Finalized(argument);
                for (var end = 10; end < 20; end++) sum.AddTo(end);
                return sum.Total;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int PlainMadeSum(int argument)
            {
                var sum = Plain.Make(argument);
                for (var end = 10; end < 20; end++) sum.AddTo(end);
                return sum.Total;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int FinalizedMadeSum(int argument)
            {
                var sum = Finalized.Make(argument);
                for (var end = 10; end < 20; end++) sum.AddTo(end);
                return sum.Total;
            }
        }

        public sealed class Plain(int start)
        {
            public int Total = start;

            public static Plain Make(int start) => new Plain(start);

            public void AddTo(int end)
            {
                if (end % 3 != 1) Total += end * 3; else Total -= end ^ 7;
                if (end % 5 != 2) Total += end * 5; else Total -= end ^ 9;
                if (end % 7 != 3) Total += end * 7; else Total -= end ^ 11;
                if (end % 9 != 4) Total += end * 9; else Total -= end ^ 13;
                if (end % 11 != 5) Total += end * 11; else Total -= end ^ 15;
                if (end % 13 != 6) Total += end * 13; else Total -= end ^ 17;
            }
        }

        public sealed class Finalized(int start)
        {
            public int Total = start;

            ~Finalized() => Console.WriteLine(Total);

            public static Finalized Make(int start) => new Finalized(start);

            public void AddTo(int end)
            {
                if (end % 3 != 1) Total += end * 3; else Total -= end ^ 7;
                if (end % 5 != 2) Total += end * 5; else Total -= end ^ 9;
                if (end % 7 != 3) Total += end * 7; else Total -= end ^ 11;
                if (end % 9 != 4) Total += end * 9; else Total -= end ^ 13;
                if (end % 11 != 5) Total += end * 11; else Total -= end ^ 15;
                if (end % 13 != 6) Total += end * 13; else Total -= end ^ 17;
            }
        }
        """;

    // A finalizer sees its object, so the object is made and its calls stay, where the method makes it or calls what does.
    // Without fusion the class with no finalizer keeps them too, and so it does at Oz, whose limit its method is past.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    public void AnObjectWithAFinalizerIsNotFused(FinalWasmOptimization optimization, bool fuses)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", FinalizerSource);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] methods = ["PlainSum", "PlainMadeSum", "FinalizedSum", "FinalizedMadeSum"];
        Assert.Equal(
            [("PlainSum", !fuses), ("PlainMadeSum", !fuses), ("FinalizedSum", true), ("FinalizedMadeSum", true)],
            methods.Select(name => (name, Calls(name))));

        bool Calls(string name) => Bodies(program, name).Any(static body => body.Body.Instructions.Any(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "AddTo" }));
    }

    // What FusedReferenceQueryCorpusTests runs, with a collection before each allocation in some runs, is fused code.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheReferenceQueryCorpusIsFused(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", FusedReferenceQueryCorpusTests.Source);
        var options = CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.FusedReferenceQueries.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] queries =
        [
            "Filtered", "Projected", "Captured", "CapturedAndChanged", "OnlyTheQueryHoldsItsSource", "Nested", "LeftEarly", "LambdaThrows",
            "SourceChanges", "Pairs", "Linked",
        ];
        Assert.Equal([], queries.Where(query => MakesQuery(program, query)));
    }

    // What HeldDelegateCorpusTests runs calls a delegate's method directly where its local holds just that delegate, and
    // Invoke where it may hold another, several or none.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AHeldDelegateIsCalledDirectlyWhereItIsKnown(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", HeldDelegateCorpusTests.Source);
        var options = CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.HeldDelegates.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] direct = ["Static", "BoxedTarget", "ObjectTarget", "ClosedStatic", "Captured", "Throwing", "Allocating"];
        string[] invoked = ["Chosen", "Multicast", "MayBeNull", "Reassigned"];
        Assert.Equal([], direct.Concat(invoked).Where(name => MakesQuery(program, name)));
        Assert.Equal(invoked, direct.Concat(invoked).Where(name => Bodies(program, name).Any(static body => body.Body.Instructions.Any(
            static instruction => instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Invoke" }))));
    }

    // In the method, or the copy made for the one list it is passed.
    private static bool MakesQuery(ReachableProgram program, string name) =>
        Bodies(program, name).Any(static body => body.Body.Instructions.Any(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var called } &&
            (instruction.Operation == CilOperation.NewObject || called.Signature.ReturnType == CliValueKind.ManagedReference) &&
            called.DeclaringType.CanonicalName.Contains("System.Linq.Enumerable", StringComparison.Ordinal)));

    private static ManagedMethodBody[] Bodies(ReachableProgram program, string name)
    {
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Where(body => body.Method.DeclaringType.CanonicalName.EndsWith("EntryPoint", StringComparison.Ordinal) &&
                body.Method.Definition.Name == name).ToArray();
        Assert.NotEmpty(bodies);
        return bodies;
    }
}
