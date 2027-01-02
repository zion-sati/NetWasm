// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A type the program knows only from an object's GetType(), in a program that runs class constructors by their types' handles.
public sealed class ObjectTypeClassConstructorCorpusTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
        [FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    // An optimization that reads which class an object is of adds no code to the program: the class constructor makes the one
    // instance without a buffer, and the code for a missing buffer was left out before.
    [Theory]
    [MemberData(nameof(Levels))]
    public void ReadingAnObjectsClassAddsNoClassConstructor(FinalWasmOptimization optimization) => runner.Run(new(
        "ClassReadFromObject" + optimization, "NetWasm.Correctness.ObjectTypes", Reader, [.. Enumerable.Range(0, 4)])
    {
        Optimization = optimization,
        ExecuteOptimizedWasm = optimization != FinalWasmOptimization.O0,
        ExecuteWasm64 = true,
    });

    // The handle of an object's type runs its class constructor, whatever an optimization knows of the object.
    [Theory]
    [MemberData(nameof(Levels))]
    public void AnObjectsTypeRunsItsClassConstructor(FinalWasmOptimization optimization) => runner.Run(new(
        "ClassConstructorOfObject" + optimization, "NetWasm.Correctness.ObjectTypes", Constructors, [.. Enumerable.Range(0, 12)])
    {
        Optimization = optimization,
        ExecuteOptimizedWasm = optimization != FinalWasmOptimization.O0,
        ExecuteWasm64 = true,
    });

    private const string Reader = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.ObjectTypes;

            public class Reader
            {
                public static readonly Reader Null = new();
                private readonly byte[]? _buffer;
                private Reader() { }
                public Reader(int size) => _buffer = new byte[size];
                public int Size() => Measure(_buffer);
                public int NameLength() => GetType().Name.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Measure(byte[]? buffer)
                {
                    if (buffer is null) return Missing.Report();
                    return buffer.Length;
                }
            }

            public static class Missing
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Report() => Registered.Count == 100 ? -1 : -2;
            }

            public static class Registered
            {
                public static int Count;
                private static readonly int s_first = ++Count;
            }

            public static class EntryPoint
            {
                public static int Trace() => Registered.Count;

                public static int Run(int input)
                {
                    RuntimeHelpers.RunClassConstructor(typeof(Registered).TypeHandle);
                    var reader = new Reader(input + 3);
                    return reader.Size() * 100 + reader.NameLength();
                }
            }
            """;

    private const string Constructors = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.ObjectTypes;

            public static class Log { public static int Sum; public static int Add(int value) { Sum += value; return value; } }

            // Nothing reads the fields, so only the type's handle runs their initializers.
            public sealed class Closed { private static readonly int s_one = Log.Add(1); public int Value = 1; }
            public class Open { private static readonly int s_one = Log.Add(10); public int Value = 2; }
            public class Base { private static readonly int s_one = Log.Add(100); public int Value = 3; }
            public class Derived : Base { private static readonly int s_one = Log.Add(1000); }
            public struct Plain { private static readonly int s_one = Log.Add(10000); public int Value; }
            public interface IShape { int Area(); }
            public struct Square : IShape { private static readonly int s_one = Log.Add(100000); public int Side; public int Area() => Side * Side; }
            public class Holder<T> { private static readonly int s_one = Log.Add(1000000 * Unsafe.SizeOf<T>()); public T? Value; }
            public class Twice { private static readonly int s_one = Log.Add(5); }
            public class Compared { private static readonly int s_one = Log.Add(7); }
            public class Own { private static readonly int s_one = Log.Add(11); public Type Mine() => GetType(); }
            public class NoConstructor { public int Value = 5; }
            public enum Color { Red, Green }

            public static class EntryPoint
            {
                public static int Trace() => Log.Sum;

                public static int Run(int input)
                {
                    var before = Log.Sum;
                    switch (input)
                    {
                        case 0: RuntimeHelpers.RunClassConstructor(new Closed { Value = input }.GetType().TypeHandle); break;
                        case 1: Initialize(new Open { Value = input }); break;
                        case 2: InitializeBase(new Derived { Value = input }); break;
                        case 3: RuntimeHelpers.RunClassConstructor(new Plain { Value = input }.GetType().TypeHandle); break;
                        case 4: InitializeShape(new Square { Side = input }); break;
                        case 5: Initialize(new Holder<int> { Value = input }); break;
                        case 6: Initialize(new Holder<long> { Value = input }); break;
                        case 7: Initialize(new NoConstructor()); break;
                        case 8: Initialize(Color.Green); Initialize("text"); Initialize(new int[3]); break;
                        case 9: InitializeCompared(new Compared()); break;
                        case 10: RuntimeHelpers.RunClassConstructor(new Own().Mine().TypeHandle); break;
                        default: Initialize(new Twice()); Initialize(new Twice()); break;
                    }
                    return Log.Sum - before;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Initialize(object value) => RuntimeHelpers.RunClassConstructor(value.GetType().TypeHandle);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void InitializeBase(Base value) => RuntimeHelpers.RunClassConstructor(value.GetType().TypeHandle);

                // The comparison is known, so typeof(Compared) goes.
                private static void InitializeCompared(Compared value)
                {
                    if (value.GetType() == typeof(Compared)) RuntimeHelpers.RunClassConstructor(value.GetType().TypeHandle);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void InitializeShape(IShape value) => RuntimeHelpers.RunClassConstructor(value.GetType().TypeHandle);
            }
            """;
}
