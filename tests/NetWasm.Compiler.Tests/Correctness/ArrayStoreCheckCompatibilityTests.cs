// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class ArrayStoreCheckCompatibilityTests(CorrectnessTestRunner runner)
{
    // Stores into arrays with an exact element type skip the covariant check;
    // every other reference store must still throw ArrayTypeMismatchException
    // exactly where desktop .NET does.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm32-Direct-Linked")]
    public void ArrayStoreChecksMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("ArrayStoreChecks", "ArrayStoreChecks", Source, [0, 1, 5])
        {
            Optimization = optimization,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    // The compiler sees through a cast it knows the answer of, a local that only passes an array on and the object of a
    // query it writes as a loop, so a store the source makes into an object[] can find the string[] it was made of.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O1, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm64-Direct-Linked")]
    public void AnArraySeenUnderAnotherTypeMatchesDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("ArrayStoresThroughOtherTypes", "ArrayStoresThroughOtherTypes", OtherTypes, [.. Enumerable.Range(0, 31)])
        {
            Optimization = optimization,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string OtherTypes = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        namespace ArrayStoresThroughOtherTypes;

        public class Animal { }
        public sealed class Dog : Animal { }
        public sealed class Kennel { private readonly Dog[] _dogs = [new Dog()]; public Animal[] Animals => _dogs; public Dog[] Dogs => _dogs; }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            // What each form stored, and how many objects that are no strings the array has after it.
            public static int Run(int form)
            {
                string[] names = ["a", "b"];
                int[] numbers = [1, 2, 3];
                var result = 0;
                try { result = Store(form, names, numbers, new object()); }
                catch (ArrayTypeMismatchException) { result = 1000; }
                foreach (object? name in (object?[])names) if (name is not string) result += 10_000;
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Store(int form, string[] names, int[] numbers, object value) => form switch
            {
                0 => Cast(names, value),
                1 => ByObject(names, value),
                2 => ByArray(names, value),
                3 => ByList(names, value),
                4 => BySequence(names, value),
                5 => AsCast(names, value),
                6 => IsCast(names, value),
                7 => Made(value),
                8 => Generic<string>.Store(names, value),
                9 => BesideAQuery(names, numbers, value),
                10 => InAQuery(names, value),
                11 => InlinedBesideAQuery(names, numbers, value),
                12 => GenericBesideAQuery(names, numbers, value),
                13 => ListBesideAQuery(names, numbers, value),
                14 => MadeBesideAQuery(numbers, value),
                15 => ThroughAProperty(new Kennel(), new Animal()),
                16 => BesideAQuery(names, numbers, "c"),
                17 => Cast(names, "c"),
                18 => BySequence(names, null),
                // Two arrays of different types meet, so neither's element type is that of both.
                19 or 20 => MadeEitherWay(form == 19, value),
                21 or 22 => EitherArgument(names, [new Dog()], form == 21, value),
                23 => EitherArgument(names, [new Dog()], true, "c"),
                24 => EitherArgument(names, [new Dog()], false, new Dog()),
                // A Func<string>[] is a Func<object>[], and an Action<object>[] an Action<string>[].
                25 => Delegates(new Func<string>[1], static () => new object()),
                26 => GenericItem<Func<object>>(new Func<string>[1], static () => new object()),
                27 => Handlers(new Action<object>[1], static _ => { }),
                28 => Delegates(new Func<object>[1], static () => new object()),
                29 => Delegates(new Func<string>[1], static () => "c"),
                _ => Counters(new Func<int>[1], static () => 7),
            };

            private static void Set(object[] items, object? value) => items[0] = value!;

            private static void SetItem<T>(T[] items, T value) => items[0] = value;

            private static object[] Items(IEnumerable<object> items) => (object[])items;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Cast(string[] names, object value) { ((object[])(object)names)[0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByObject(string[] names, object value) { object items = names; ((object[])items)[0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByArray(string[] names, object value) { Array items = names; ((object[])items)[0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByList(string[] names, object value) { IList items = names; ((object[])items)[0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BySequence(string[] names, object? value) { Set(Items(names), value); return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AsCast(string[] names, object value) { object items = names; (items as object[])![0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IsCast(string[] names, object value) { object items = names; if (items is object[] objects) objects[0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Made(object value) { IEnumerable<object> items = new string[1]; ((object[])items)[0] = value; return items.First() is string ? 1 : 2; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MadeEitherWay(bool narrow, object value) { (narrow ? new string[2] : new object[2])[0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EitherArgument(string[] names, Dog[] dogs, bool first, object value) { (first ? (object[])names : dogs)[0] = value; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Delegates(Func<object>[] makers, Func<object> maker) { makers[0] = maker; return makers[0]() is string ? 1 : 2; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int GenericItem<T>(T[] items, T item) { items[0] = item; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Handlers(Action<string>[] handlers, Action<string> handler) { handlers[0] = handler; return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counters(Func<int>[] counters, Func<int> counter) { counters[0] = counter; return counters[0](); }

            private static class Generic<T> where T : class
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Store(T[] names, object value) { object items = names; ((object[])items)[0] = value; return 1; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BesideAQuery(string[] names, int[] numbers, object value)
            {
                object[] items = names;
                var sum = 0;
                foreach (var number in numbers.Select(static number => number + 1)) sum += number;
                items[0] = value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InAQuery(string[] names, object value)
            {
                object[] items = names;
                var sum = 0;
                foreach (var length in items.Select(static item => item.ToString()!.Length)) { sum += length; items[0] = value; }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InlinedBesideAQuery(string[] names, int[] numbers, object value)
            {
                Set(names, value);
                return numbers.Where(static number => number > 1).Sum();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int GenericBesideAQuery(string[] names, int[] numbers, object value)
            {
                var sum = 0;
                foreach (var number in numbers.Select(static number => number + 1)) sum += number;
                SetItem<object>(names, value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ListBesideAQuery(string[] names, int[] numbers, object value)
            {
                IList<object> items = names;
                var sum = 0;
                foreach (var number in numbers.Skip(1).Select(static number => number + 1)) sum += number;
                items[0] = value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MadeBesideAQuery(int[] numbers, object value)
            {
                object[] items = new string[1];
                var sum = 0;
                foreach (var number in numbers.Select(static number => number + 1)) sum += number;
                items[0] = value;
                return sum + (items[0] is string ? 1 : 0);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ThroughAProperty(Kennel kennel, Animal animal)
            {
                for (var index = 0; index < 1; index++) kennel.Animals[index] = animal;
                return ((Animal)kennel.Dogs[0]) is Dog ? 1 : 2;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace ArrayStoreChecks;

        public class Animal { public int Legs; }
        public class Dog : Animal { }
        public sealed class Leaf { public int Value; }
        public sealed class Box<T> { public T Item = default!; }

        public static class EntryPoint
        {
            private static Leaf[] s_leaves = new Leaf[4];
            private static Animal[] s_animals = new Dog[4];

            public static int Trace() => 0;

            public static int Run(int seed)
            {
                var total = Exact(seed) + Covariant(seed) + Generic(seed);
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Exact(int seed)
            {
                var leaves = new Leaf[seed + 2];
                for (var index = 0; index < leaves.Length; index++) leaves[index] = new Leaf { Value = index + seed };
                leaves[0] = null!;
                var strings = new[] { "a", "bb", seed.ToString() };
                strings[1] = "ccc";
                s_leaves[seed % 4] = leaves[^1];
                var boxes = new Box<int>[2];
                boxes[1] = new Box<int> { Item = seed };
                var holder = new Holder(seed);
                holder.Leaves[seed % 3] = new Leaf { Value = 7 };
                Fill(leaves, new Leaf { Value = 11 });
                // The array stays on the stack across the branches of each value.
                for (var index = 0; index < leaves.Length; index++)
                    leaves[index] = index % 3 == 0 ? leaves[index] : new Leaf { Value = seed > index ? index : seed };
                var list = new List<Leaf>();
                for (var index = 0; index < 5 + seed; index++) list.Add(new Leaf { Value = index });
                var sum = 0;
                foreach (var leaf in leaves) sum += leaf?.Value ?? 100;
                foreach (var leaf in list) sum += leaf.Value;
                return sum + strings[1].Length + strings[2].Length + boxes[1].Item + s_leaves[seed % 4].Value +
                    holder.Leaves[seed % 3].Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(Leaf[] leaves, Leaf leaf)
            {
                for (var index = 1; index < leaves.Length; index += 2) leaves[index] = leaf;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Covariant(int seed)
            {
                var result = 0;
                object[] objects = seed == 1 ? new object[2] : new string[2];
                try { objects[0] = "text"; result += 1; } catch (ArrayTypeMismatchException) { result += 10; }
                try { objects[1] = seed; result += 100; } catch (ArrayTypeMismatchException) { result += 1000; }
                try { s_animals[0] = new Dog(); result += 10_000; } catch (ArrayTypeMismatchException) { result += 20_000; }
                try { s_animals[1] = new Animal(); result += 40_000; } catch (ArrayTypeMismatchException) { result += 80_000; }
                Animal[] animals = seed == 5 ? new Animal[1] : new Dog[1];
                try { Store(animals, new Animal()); result += 160_000; } catch (ArrayTypeMismatchException) { result += 320_000; }
                try { animals[0] = null!; result += 640_000; } catch (ArrayTypeMismatchException) { result += 1_280_000; }
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Store<T>(T[] values, T value) => values[0] = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Generic(int seed)
            {
                var leaves = new Leaf[2];
                Store(leaves, new Leaf { Value = seed });
                var names = new string[1];
                Store(names, "name");
                object[] mixed = seed == 0 ? new Leaf[1] : new object[1];
                try { Store(mixed, (object)"wrong"); return leaves[0].Value + names[0].Length + 1; }
                catch (ArrayTypeMismatchException) { return leaves[0].Value + names[0].Length + 2; }
            }

            private sealed class Holder(int seed)
            {
                public readonly Leaf[] Leaves = new Leaf[3 + seed];
            }
        }
        """;
}
