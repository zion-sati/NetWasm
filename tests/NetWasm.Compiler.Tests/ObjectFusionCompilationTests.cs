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
        // Its object could be any of several, one for each kind of source, and each gets a path of its own.
        Assert.Equal(!fuses, MakesQuery(program, "Unknown"));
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
    [InlineData(FinalWasmOptimization.O1, "Sum")]
    [InlineData(FinalWasmOptimization.O3, "Sum")]
    [InlineData(FinalWasmOptimization.Os, "Sum")]
    [InlineData(FinalWasmOptimization.Oz, "Sum")]
    // The count runs in a method of LINQ's own, which takes the combined condition.
    [InlineData(FinalWasmOptimization.O1, "Count")]
    [InlineData(FinalWasmOptimization.O3, "Count")]
    [InlineData(FinalWasmOptimization.Os, "Count")]
    [InlineData(FinalWasmOptimization.Oz, "Count")]
    public void AQueryOfTwoConditionsKeepsNoClosure(FinalWasmOptimization optimization, string end)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", $$"""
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
                    source.Where(static item => item > 3).Where(static item => item % 2 == 0).{{end}}();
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

    // An iterator over an array counts twice, its state and the index it works out of it. In the method that runs it one
    // counter and one test of the array's length are left, so the loop takes vectors as the loop over the array itself does.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AFilterOverAnArrayRunsAsVectors(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Print(int argument)
                {
                    var source = new int[argument];
                    Console.WriteLine(ByHand(source) + Query(source));
                    return 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long ByHand(int[] source)
                {
                    var total = 0L;
                    foreach (var number in source) if ((number & 1) != 0) total += number;
                    return total;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long Query(int[] source)
                {
                    var total = 0L;
                    foreach (var number in source.Where(static number => (number & 1) != 0)) total += number;
                    return total;
                }
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        Assert.All(["ByHand", "Query"], name => Assert.Contains(Bodies(program, name).SelectMany(static body => body.Body.Instructions),
            static instruction => instruction.Operand is CilOperand.MethodInstance
            {
                Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "LoadUnsafe" },
            }));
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

    // An iterator over another one: twice the size mode's budget as written, and within it once its own object is gone.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Os, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void AnIteratorMethodOverAnotherSequenceKeepsNoIterator(FinalWasmOptimization optimization, bool fuses)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Collections.Generic;

            public static class EntryPoint
            {
                public static int Print(int argument)
                {
                    Console.WriteLine(PassingSum(new List<int> { argument, 4, 9 }));
                    Console.WriteLine(PassingSum(new[] { argument, 5 }));
                    return 0;
                }

                private static IEnumerable<int> Passing(IEnumerable<int> values)
                {
                    foreach (var value in values)
                    {
                        if ((value & 1) != 0) yield return value;
                    }
                }

                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static int PassingSum(IEnumerable<int> values)
                {
                    var sum = 0;
                    foreach (var value in Passing(values)) sum += value;
                    return sum;
                }
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
        };

        var program = NetWasmCompiler.Compile(options).Program;

        Assert.Equal(fuses, !Bodies(program, "PassingSum").SelectMany(static body => body.Body.Instructions).Any(static instruction =>
            instruction.Operation == CilOperation.NewObject || instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Passing" }));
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
    // Without fusion the class with no finalizer keeps them too.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    [InlineData(FinalWasmOptimization.O0, false)]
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

    // What HeldArgumentCorpusTests runs is fused code: an operator is called on each query with a lambda made after it.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AQueryUnderALambdaKeepsNoIterator(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", HeldArgumentCorpusTests.Source);
        var options = CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.HeldArguments.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] queries = ["Folded", "AnyLong", "Total", "FirstAfter", "LambdaThrows", "InATry"];
        Assert.Equal([], queries.Where(query => MakesQuery(program, query)));
    }

    // The outer iterator's enumerator field held null or the inner iterator, which goes once that is known.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnIteratorOverAnotherKeepsNeither(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", NestedIteratorCorpusTests.Source);
        var options = CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.NestedIterators.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] queries = ["OddUnderWhere", "Chain", "LoggedChain"];
        Assert.Equal([], queries.Where(query => MakesQuery(program, query) || MakesIterator(program, query)));
    }

    // A List's enumerator is a field of the iterator that calls its methods in place, and lock passes the flag that says it
    // has the gate by reference: neither call keeps the address.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnIteratorThatLendsItsFieldsKeepsNoObject(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", LentFieldCorpusTests.Source);
        var options = CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.LentFields.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] loops = ["Odd", "ArrayInLock", "ListInLock", "Changed", "Words"];
        Assert.Equal([], loops.Where(loop => MakesIterator(program, loop)));
    }

    // Take's iterator counts in its state, and hides the calls on the one it limits until it is gone. With a limit that is no
    // constant Take may return an empty array too, and only the count's range says that its first states never come back.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnIteratorThatCountsKeepsNeither(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", CountedIteratorCorpusTests.Source);
        var options = CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.CountedIterators.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] queries = ["Limited2", "Logged2", "Changed2", "Broken2", "InALoop2", "Limited", "Guarded", "LimitedLogged", "Changed", "Broken", "OfAnArray2", "OfAnArray"];
        Assert.DoesNotContain(queries, query => MakesQuery(program, query) || MakesIterator(program, query));
        // An empty array's enumerator goes too, and with it the block that would dispose it.
        Assert.All(Bodies(program, "OfAnArray2").Concat(Bodies(program, "OfAnArray")), static body => Assert.Empty(body.Body.ExceptionRegions));
    }

    // An iterator method that loops over a sequence of any class: its object goes, and the block that disposes the sequence
    // is taken apart into the code that gets the enumerator and the code that uses it. One of them disposes it once an
    // exception leaves the loop, also where the iterator loops over another.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnIteratorOverASequenceTestsItsStateNoMore(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", SequenceIteratorCorpusTests.Source);
        var options = CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.SequenceIterators.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] loops = ["Own", "Filtered", "TwoDeep", "WithCleanup", "Caught", "InAWhen"];
        Assert.Equal([], loops.Where(loop => MakesQuery(program, loop) || MakesIterator(program, loop)));
        // A method with an exception filter keeps its locals as they are, and with them the iterator's own clean-up.
        Assert.Equal([], loops.Except(["InAWhen"]).Where(loop => Bodies(program, loop).Any(static body =>
            body.Body.ExceptionRegions.Count(static region => region.Kind == CilExceptionRegionKind.Fault) > 1)));
    }

    // Each of these iterators runs one of several loops, and a fusion brings in all of them before it knows which one is
    // left. The size mode counts what is left, so the loop runs in the method that asks for the elements there too.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AQueryOfTheLastElementsRunsInItsMethod(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System.Collections.Generic;
            using System.Linq;

            public static class EntryPoint
            {
                public static int Run(int argument)
                {
                    for (var i = 0; i < 4; i++) s_list.Add(new Item { Key = argument + i });
                    return Last() + ButLast();
                }

                private sealed class Item { public int Key; }

                private static readonly List<Item> s_list = new List<Item>();

                private static int Last()
                {
                    var sum = 0;
                    foreach (var x in s_list.TakeLast(2)) sum += x.Key;
                    return sum;
                }

                private static int ButLast()
                {
                    var sum = 0;
                    foreach (var x in s_list.SkipLast(2)) sum += x.Key;
                    return sum;
                }
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] operators = ["TakeLast", "SkipLast"];
        Assert.Equal([], Bodies(program, "Last").Concat(Bodies(program, "ButLast")).SelectMany(static body => body.Body.Instructions)
            .Select(static instruction => (instruction.Operand as CilOperand.MethodInstance)?.Value.Definition.Name).Where(operators.Contains));
    }

    // A query enumerated a second time makes a new iterator unless nothing has started its own: whichever it is goes. The
    // list may be null as far as the methods know, so Where is a call until fusion takes it in.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AQueryRunTwiceKeepsNoIterator(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            public static class EntryPoint
            {
                private static List<int> s_list;

                public static int Print(int argument)
                {
                    if (argument > 0) s_list = new List<int> { argument, 1, 2, 3 };
                    Console.WriteLine(CountedThenSummed(s_list));
                    Console.WriteLine(SummedThenCounted(s_list));
                    return 0;
                }

                private static long CountedThenSummed(List<int> list)
                {
                    var odd = list.Where(x => (x & 1) != 0);
                    long sum = odd.Count();
                    foreach (var x in odd) sum += x;
                    return sum;
                }

                private static long SummedThenCounted(List<int> list)
                {
                    var odd = list.Where(x => (x & 1) != 0);
                    long sum = 0;
                    foreach (var x in odd) sum += x;
                    return sum + odd.Count();
                }
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] queries = ["CountedThenSummed", "SummedThenCounted"];
        Assert.Equal([], queries.Where(query => MakesQuery(program, query)));
    }

    // Whoever brought the iterator into the method: over a list that is never null the operator is inlined before anything is
    // fused, and two operators leave one iterator that a fusion brought.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AQueryRunTwiceKeepsNoIteratorThatWasInlined(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            public static class EntryPoint
            {
                private static List<int> s_list;

                public static int Print(int argument)
                {
                    if (argument > 0) s_list = new List<int> { argument, 1, 2, 3 };
                    var list = new List<int> { argument, 1, 2, 3 };
                    Console.WriteLine(CountedThenSummed(list));
                    Console.WriteLine(SummedThenCounted(list));
                    Console.WriteLine(Projected(s_list));
                    return 0;
                }

                private static long CountedThenSummed(List<int> list)
                {
                    var odd = list.Where(x => (x & 1) != 0);
                    long sum = odd.Count();
                    foreach (var x in odd) sum += x;
                    return sum;
                }

                private static long SummedThenCounted(List<int> list)
                {
                    var odd = list.Where(x => (x & 1) != 0);
                    long sum = 0;
                    foreach (var x in odd) sum += x;
                    return sum + odd.Count();
                }

                private static long Projected(List<int> list)
                {
                    var odd = list.Where(x => (x & 1) != 0).Select(x => x * 3);
                    long sum = odd.Count();
                    foreach (var x in odd) sum += x;
                    return sum;
                }
            }
            """);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        };

        var program = NetWasmCompiler.Compile(options).Program;

        string[] queries = ["CountedThenSummed", "SummedThenCounted", "Projected"];
        Assert.Equal([], queries.Where(query => MakesQuery(program, query)));
    }

    // What HeldDelegateCorpusTests runs calls a delegate's method directly where its local holds just that delegate, as it does
    // in each copy of the method that chooses one of two by an argument, and Invoke where it may hold another, several or none.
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

        string[] direct = ["Static", "BoxedTarget", "ObjectTarget", "ClosedStatic", "Captured", "Throwing", "Allocating", "Chosen"];
        string[] invoked = ["Multicast", "MayBeNull", "Reassigned"];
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

    // The program's own iterator methods: the class the C# compiler writes for one, or a call that returns it.
    private static bool MakesIterator(ReachableProgram program, string name) =>
        Bodies(program, name).Any(static body => body.Body.Instructions.Any(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var called } &&
            (called.DeclaringType.CanonicalName.Contains(">d__", StringComparison.Ordinal) ||
                called.Signature.ReturnSignatureType.CanonicalName.Contains("IEnumerable", StringComparison.Ordinal))));

    // But the copy made for a null list: all it does is throw.
    private static ManagedMethodBody[] Bodies(ReachableProgram program, string name)
    {
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Where(body => body.Method.DeclaringType.CanonicalName.EndsWith("EntryPoint", StringComparison.Ordinal) &&
                body.Method.Definition.Name == name && !body.Method.CanonicalName.EndsWith("[0=null]", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(bodies);
        return bodies;
    }
}
