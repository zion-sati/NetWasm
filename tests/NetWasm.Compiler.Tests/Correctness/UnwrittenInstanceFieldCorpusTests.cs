// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Instance fields no reachable code writes read as their default, through this, as desktop reads them; fields written
// anywhere (a constructor the program runs, a store through a reference, a derived class) keep their values, as do
// fields written only through their address (Volatile.Write, Interlocked.Exchange and CompareExchange,
// LazyInitializer, an out or ref argument, a ref local, a ref return, a member of a struct field); and objects
// whose fields the runtime or the compiler fills (strings, exceptions) are left alone. A throwing UTF8Encoding still
// throws on invalid bytes, and Encoding.UTF8 still replaces them. A null receiver still throws NullReferenceException.
// A field one generic instantiation writes (directly, through a derived class's code, or from outside) keeps its values
// there, and reads as its default in an instantiation nothing writes. A read through a receiver other than `this` (an
// inlined getter's) reads the default too and still throws on a null receiver; a struct's field is left alone, since a
// struct is written whole (here through memory) without the field being named. Fields one statement resets to zero read
// as their default, and fields one statement gives another value (a chained assignment, one that widens) keep it.
// A long whose only plain store resets it keeps what Interlocked.Add, a pointer or an expression tree gives it.
public sealed class UnwrittenInstanceFieldCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void UnwrittenInstanceFieldsReadAsDesktopReadsThem() =>
        runner.Run(new(
            "UnwrittenInstanceFieldCorpus",
            "NetWasm.Correctness.UnwrittenInstanceFields",
            Source,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19])
        {
            AllowUnsafe = true,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    internal const string Source = """
            using System;
            using System.Linq.Expressions;
            using System.Text;
            using System.Runtime.InteropServices;
            using System.Threading;

            // The fields nothing assigns are the point.
            #pragma warning disable CS0649

            namespace NetWasm.Correctness.UnwrittenInstanceFields;

            public class Settings
            {
                private bool _strict;
                private int _limit;
                private string? _name;

                public Settings() { }

                // Never called: the only writer of _strict and _limit.
                public Settings(bool strict, int limit) { _strict = strict; _limit = limit; }

                public int Describe() => (_strict ? 100 : 1) + _limit + (_name is null ? 10 : 20);
            }

            public class Counter
            {
                private int _count;

                public int Bump() => Interlocked.Increment(ref _count) + _count;
            }

            public class Base
            {
                protected long Value;

                public long Read() => Value * 3 + 1;
            }

            public sealed class Writer : Base
            {
                public Writer(long value) => Value = value;
            }

            public sealed class Reader : Base { }

            public sealed class Box<T>
            {
                private T? _value;

                public bool IsDefault() => System.Collections.Generic.EqualityComparer<T>.Default.Equals(_value, default);
            }

            public class Slot<T>
            {
                private int _count;
                public int Visible;

                public void Add() => _count++;

                public int Count => _count + Visible;
            }

            public sealed class DerivedSlot<T> : Slot<T>
            {
                public void AddTwice()
                {
                    Add();
                    Add();
                }
            }

            public sealed class Plain
            {
                public int Never;
                public string? Name;
            }

            public struct Pair
            {
                public int A;
                public int B;
            }

            public sealed class ByAddress
            {
                private int _volatile;
                private object? _exchanged;
                private string? _lazy;
                private int _out;
                private int _byRef;
                private int _refLocal;
                private int _refReturn;
                private int _compared;
                private Pair _pair;

                public void Fill(int input)
                {
                    Volatile.Write(ref _volatile, input + 1);
                    Interlocked.Exchange(ref _exchanged, "x");
                    LazyInitializer.EnsureInitialized(ref _lazy, () => "lazy");
                    Produce(out _out, input);
                    Store(ref _byRef, input * 3);
                    ref var local = ref _refLocal;
                    local = input + 4;
                    Slot() = input + 5;
                    Interlocked.CompareExchange(ref _compared, input + 6, 0);
                    _pair.A = input + 7;
                }

                public int Read() => _volatile + (_exchanged is null ? 0 : 10) + (_lazy?.Length ?? 0) * 100 +
                    _out * 1000 + _byRef + _refLocal * 3 + _refReturn * 5 + _compared * 7 + _pair.A * 11;

                private ref int Slot() => ref _refReturn;

                private static void Produce(out int value, int input) => value = input + 2;

                private static void Store(ref int target, int value) => target = value;
            }

            public sealed class Chained
            {
                private int _first = 1;
                private int _second;
                private int _third;
                private long _wide;
                private int _narrow;
                private nint _native;
                private int _mixed;
                private long _mixedWide;
                private double _real;
                private double _negative;
                private static int s_shared;
                private int _own;

                public void Reset()
                {
                    _second = _third = 0;
                    _wide = _narrow = 0;
                    _native = 0;
                    _real = 0.0;
                }

                public void Fill(int input)
                {
                    _first = _mixed = 0;
                    _mixedWide = _mixed = input + 3;
                    _negative = -0.0;
                    _own = s_shared = input + 2;
                }

                public long Read() => _first + _second * 10L + _third * 100L + _wide * 1000 + _narrow * 7 + (long)_native +
                    _mixed * 3 + _mixedWide * 5 + (long)_real + (double.IsNegative(_negative) ? 10000 : 0) + _own * 11 + s_shared * 13;
            }

            public sealed class ResetThenAdded
            {
                private long _count;

                public long Run(int input)
                {
                    _count = 0;
                    Interlocked.Add(ref _count, input);
                    return _count;
                }
            }

            public sealed class ResetThenPointedAt
            {
                private long _count;

                public unsafe long Run(int input)
                {
                    _count = 0;
                    fixed (long* count = &_count) *count = input * 2L;
                    return _count;
                }
            }

            public sealed class ResetThenAssigned
            {
                private long _count;

                public long Run(int input)
                {
                    _count = 0;
                    Expression<Func<ResetThenAssigned, long>> read = counter => counter._count;
                    var count = Expression.Field(Expression.Constant(this), (System.Reflection.FieldInfo)((MemberExpression)read.Body).Member);
                    Expression.Lambda<Action>(Expression.Assign(count, Expression.Constant(input * 3L))).Compile()();
                    return _count;
                }
            }

            public sealed class Failure : Exception
            {
                private int _code;

                public Failure() : base("failed") { }

                public int Code() => _code + Message.Length;
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input switch
                {
                    0 => new Settings().Describe(),
                    1 => new Counter().Bump() * 10 + new Counter().Bump(),
                    2 => (int)(new Reader().Read() + new Writer(input).Read() * 7),
                    3 => (new Box<int>().IsDefault() ? 1 : 0) + (new Box<string>().IsDefault() ? 2 : 0),
                    4 => Encoding.UTF8.GetString(new byte[] { 0x68, 0x80, 0xc3, 0xa9 }).Length,
                    5 => Strict(new byte[] { 0x68, 0x80 }) * 10 + Strict(new byte[] { 0x68, 0x69 }),
                    6 => "héllo".Length + new string('x', input).Length + string.Concat("a", input.ToString()).Length,
                    7 => new Failure().Code(),
                    // A null receiver throws before the folded read, as on desktop.
                    9 => NullReceiver(input > 100 ? new Settings() : null),
                    10 => Slots(input),
                    11 => ReadOutside(new Plain()),
                    12 => ReadOutside(input > 100 ? new Plain() : null),
                    13 => MemoryMarshal.Cast<int, Pair>(new[] { input, input * 2 })[0].A * 100 +
                        MemoryMarshal.Cast<int, Pair>(new[] { input, input * 2 })[0].B,
                    14 => ByAddressRead(input),
                    15 => ChainedRead(input, fill: false),
                    16 => ChainedRead(input, fill: true),
                    17 => (int)new ResetThenAdded().Run(input),
                    18 => (int)new ResetThenPointedAt().Run(input),
                    19 => (int)new ResetThenAssigned().Run(input),
                    _ => input > 100 ? new Settings(true, 5).Describe() : new Settings().Describe() + 1,
                };

                private static int Slots(int input)
                {
                    var written = new Slot<long>();
                    written.Add();
                    written.Add();
                    var poked = new Slot<char> { Visible = input };
                    var derived = new DerivedSlot<short>();
                    derived.AddTwice();
                    derived.AddTwice();
                    return written.Count * 1000 + poked.Count * 100 + derived.Count * 10 + new Slot<byte>().Count;
                }

                private static int ByAddressRead(int input)
                {
                    var filled = new ByAddress();
                    filled.Fill(input);
                    return filled.Read();
                }

                private static int ChainedRead(int input, bool fill)
                {
                    var chained = new Chained();
                    chained.Reset();
                    if (fill) chained.Fill(input);
                    return (int)chained.Read();
                }

                private static int ReadOutside(Plain? plain)
                {
                    try
                    {
                        return plain!.Never + (plain.Name is null ? 5 : 7);
                    }
                    catch (NullReferenceException)
                    {
                        return 99;
                    }
                }

                private static int NullReceiver(Settings? settings)
                {
                    try
                    {
                        return settings!.Describe();
                    }
                    catch (NullReferenceException)
                    {
                        return 99;
                    }
                }

                private static int Strict(byte[] bytes)
                {
                    try
                    {
                        return new UTF8Encoding(false, true).GetString(bytes).Length;
                    }
                    catch (DecoderFallbackException)
                    {
                        return 7;
                    }
                }

                public static int Trace() => 0;
            }
            """;
}
