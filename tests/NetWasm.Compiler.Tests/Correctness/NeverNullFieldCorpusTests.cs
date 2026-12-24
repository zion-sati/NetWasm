// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A load of a field every store fills with a reference, after its object or class was initialized, needs no null check
// (List<T>._items in a loop over a list); every way a load can still find null throws NullReferenceException as on
// desktop: a base constructor's virtual call reading a derived field not yet stored, a field exchanged for null through its address, a null stored in a catch, a class constructor whose call
// reads its static before storing it, a constructor reading its field before storing it, a getter returning a field
// some code clears, a field a constructor fills from a parameter, a finalizer of an object whose constructor threw, a
// struct's field in default(S) and in a new array's elements.
// A field a base constructor stores, a chained constructor's store and a generic class's static stay unchecked and read
// what was stored. At every level, which must agree.
public sealed class NeverNullFieldCorpusTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void NeverNullFieldsLoadAsDesktopLoadsThem(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "NeverNullFieldCorpus" + optimization,
            "NetWasm.Correctness.NeverNullFields",
            Source,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    // An object made without its constructor holds null in every field; a program that can make one has no never-null
    // instance fields, since it may make one of any class it allocates.
    [Theory]
    [MemberData(nameof(Levels))]
    public void AnUninitializedObjectsFieldLoadsAsOnDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "NeverNullFieldUninitialized" + optimization,
            "NetWasm.Correctness.NeverNullFields",
            UninitializedSource,
            [0, 1])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    internal const string UninitializedSource = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.NeverNullFields;

            public sealed class Made
            {
                private readonly string _text;

                public Made() => _text = "made";

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Length() => _text.Length;
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input == 0 ? Uninitialized() : new Made().Length();

                private static int Uninitialized()
                {
                    var made = (Made)RuntimeHelpers.GetUninitializedObject(typeof(Made));
                    try
                    {
                        return made.Length();
                    }
                    catch (NullReferenceException)
                    {
                        return -1;
                    }
                }

                public static int Trace() => 0;
            }
            """;

    internal const string Source = """
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;
            using System.Threading;

            namespace NetWasm.Correctness.NeverNullFields;

            public sealed class Bag
            {
                private static readonly int[] s_empty = new int[0];
                private int[] _items;
                private int _count;

                public Bag() => _items = s_empty;

                public Bag(int capacity) => _items = capacity == 0 ? s_empty : new int[capacity];

                public void Add(int value)
                {
                    if (_count == _items.Length) Grow();
                    _items[_count++] = value;
                }

                private void Grow()
                {
                    var bigger = new int[_items.Length == 0 ? 4 : _items.Length * 2];
                    Array.Copy(_items, bigger, _count);
                    _items = bigger;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Sum()
                {
                    var sum = 0;
                    for (var index = 0; index < _count; index++) sum += _items[index];
                    return sum;
                }
            }

            public abstract class Announcer
            {
                protected Announcer() => Seen = Announce();

                public int Seen { get; }

                protected abstract int Announce();
            }

            public sealed class LateName : Announcer
            {
                private readonly string _name;

                public LateName() : base() => _name = "late";

                protected override int Announce()
                {
                    try
                    {
                        return _name.Length;
                    }
                    catch (NullReferenceException)
                    {
                        return -1;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Length() => _name.Length;
            }

            // A base constructor that chains to one calling a virtual method lets the object be seen before a derived
            // constructor sets its fields, as LateName's base does directly. Not inlined, so the chained call stays in
            // the base constructor rather than becoming the derived constructor's own base call.
            public abstract class Relay
            {
                public int Seen;

                [MethodImpl(MethodImplOptions.NoInlining)]
                protected Relay() : this(0) { }

                private Relay(int ignored) => Seen = Announce();

                protected abstract int Announce();
            }

            public sealed class RelayedName : Relay
            {
                private readonly string _name;

                public RelayedName() : base() => _name = "relayed";

                protected override int Announce()
                {
                    try
                    {
                        return _name.Length;
                    }
                    catch (NullReferenceException)
                    {
                        return -1;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Length() => _name.Length;
            }

            public sealed class Swapped
            {
                private string _text = "swapped";

                public void Clear() => Interlocked.Exchange(ref _text, null!);

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Length() => _text.Length;
            }

            public sealed class Caught
            {
                private string _text = "caught";

                public void Fail()
                {
                    try
                    {
                        throw new InvalidOperationException();
                    }
                    catch (InvalidOperationException)
                    {
                        _text = null!;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Length() => _text.Length;
            }

            public static class Early
            {
                public static readonly string[] Names;
                public static readonly int Seen;

                static Early()
                {
                    Seen = Peek.Length();
                    Names = new[] { "a", "bb" };
                }
            }

            public static class Peek
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Length()
                {
                    try
                    {
                        return Early.Names.Length;
                    }
                    catch (NullReferenceException)
                    {
                        return -1;
                    }
                }
            }

            public sealed class Eager
            {
                private readonly int[] _values;
                public readonly int Seen;

                public Eager(int size)
                {
                    try
                    {
                        Seen = _values!.Length;
                    }
                    catch (NullReferenceException)
                    {
                        Seen = -1;
                    }
                    _values = new int[size];
                    for (var index = 0; index < size; index++) _values[index] = index;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Sum()
                {
                    var sum = 0;
                    for (var index = 0; index < _values.Length; index++) sum += _values[index];
                    return sum;
                }
            }

            public sealed class Cleared
            {
                private string _text = "cleared";

                public void Clear() => _text = null!;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public string Get() => _text;
            }

            public sealed class Given
            {
                private readonly string _text;

                public Given(string text) => _text = text;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Length() => _text.Length;
            }

            public class Named
            {
                protected readonly string Name;

                public Named(string name) => Name = name ?? "none";
            }

            public sealed class Chained : Named
            {
                private readonly int[] _values;
                private readonly int[] _copy;

                public Chained() : this(3) { }

                public Chained(int size) : base("chained")
                {
                    _values = new int[size];
                    _copy = _values;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Total()
                {
                    var total = Name.Length;
                    for (var index = 0; index < _copy.Length; index++) total += _values[index] + 1;
                    return total;
                }
            }

            public static class Cache<T>
            {
                public static readonly T[] Empty = new T[0];
                public static readonly List<T> Items = new List<T>();
            }

            public sealed class Doomed
            {
                public static int Seen;
                private readonly string _text;

                // The exception comes from a call, so only a finalizer can see the object without its field.
                public Doomed(bool fail)
                {
                    Check(fail);
                    _text = "doomed";
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Check(bool fail)
                {
                    if (fail) throw new InvalidOperationException();
                }

                ~Doomed()
                {
                    try
                    {
                        Seen = TextLength();
                    }
                    catch (NullReferenceException)
                    {
                        Seen = -1;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private int TextLength() => _text.Length;
            }

            public struct Pair
            {
                private readonly string[] _names;

                public Pair(int count) => _names = new string[count];

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Count() => _names.Length;
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input switch
                {
                    0 => Fill(input + 10).Sum() + ListSum(input + 5),
                    1 => Announced(),
                    2 => Exchanged(input),
                    3 => CaughtNull(input),
                    4 => Early.Seen * 100 + Early.Names.Length,
                    5 => new Eager(input + 4).Seen * 1000 + new Eager(input + 4).Sum(),
                    6 => ClearedGetter(input),
                    7 => GivenNull(input),
                    8 => new Chained().Total() * 10 + new Chained(input + 2).Total(),
                    9 => Cache<int>.Empty.Length + Cache<string>.Items.Count * 10 + Cache<long>.Empty.Length * 100,
                    10 => Relayed(),
                    11 => StructOwners(input),
                    // Compiled for the finalizer's marks, not run: when a finalizer runs differs between runtimes.
                    _ => Finalized(),
                };

                private static Bag Fill(int count)
                {
                    var bag = new Bag();
                    for (var index = 0; index < count; index++) bag.Add(index);
                    return bag;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ListSum(int count)
                {
                    var list = new List<int>();
                    for (var index = 0; index < count; index++) list.Add(index * 3);
                    var sum = 0;
                    foreach (var value in list) sum += value;
                    return sum;
                }

                private static int Announced()
                {
                    var late = new LateName();
                    return late.Seen * 10 + late.Length();
                }

                private static int Relayed()
                {
                    var relayed = new RelayedName();
                    return relayed.Seen * 10 + relayed.Length();
                }

                private static int Exchanged(int input)
                {
                    var swapped = new Swapped();
                    var before = swapped.Length();
                    if (input < 100) swapped.Clear();
                    try
                    {
                        return before + swapped.Length() * 10;
                    }
                    catch (NullReferenceException)
                    {
                        return before + 1000;
                    }
                }

                private static int CaughtNull(int input)
                {
                    var caught = new Caught();
                    var before = caught.Length();
                    if (input < 100) caught.Fail();
                    try
                    {
                        return before + caught.Length() * 10;
                    }
                    catch (NullReferenceException)
                    {
                        return before + 1000;
                    }
                }

                private static int ClearedGetter(int input)
                {
                    var cleared = new Cleared();
                    var before = cleared.Get().Length;
                    if (input < 100) cleared.Clear();
                    try
                    {
                        return before + cleared.Get().Length * 10;
                    }
                    catch (NullReferenceException)
                    {
                        return before + 1000;
                    }
                }

                private static int GivenNull(int input)
                {
                    var given = new Given("given").Length();
                    try
                    {
                        return given + new Given(input < 100 ? null! : "x").Length() * 10;
                    }
                    catch (NullReferenceException)
                    {
                        return given + 1000;
                    }
                }

                // A struct's constructor need not run: default(Pair) and a new array's elements hold null.
                private static int StructOwners(int input)
                {
                    var total = new Pair(input).Count();
                    var pairs = new Pair[2];
                    try
                    {
                        total += pairs[1].Count();
                    }
                    catch (NullReferenceException)
                    {
                        total += 100;
                    }
                    try
                    {
                        total += default(Pair).Count();
                    }
                    catch (NullReferenceException)
                    {
                        total += 1000;
                    }
                    return total;
                }

                private static int Finalized()
                {
                    Doomed.Seen = 0;
                    Abandon();
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    return Doomed.Seen;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Abandon()
                {
                    try
                    {
                        _ = new Doomed(true);
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }

                public static int Trace() => 0;
            }
            """;
}
