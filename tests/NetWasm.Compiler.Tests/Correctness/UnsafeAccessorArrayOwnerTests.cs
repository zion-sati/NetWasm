// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// UnsafeAccessor on an array type. The CLR binds a constructor accessor to the array's constructors (an int length
// for each single-dimensional level down a jagged array, or each dimension's length, or its lower bound and length,
// for a multidimensional one) and finds no method or field on an array (unsafeaccessors.cpp, TrySetTargetMethod's
// introduced-method search). Every scenario returns 1 when it behaves as desktop .NET 11 does, at every preset.
public sealed class UnsafeAccessorArrayOwnerTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string, FinalWasmOptimization> Cases
    {
        get
        {
            var data = new TheoryData<string, FinalWasmOptimization>();
            foreach (var (name, _) in Programs)
            {
                foreach (var optimization in new[]
                {
                    FinalWasmOptimization.None, FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                    FinalWasmOptimization.O3, FinalWasmOptimization.Oz,
                })
                {
                    data.Add(name, optimization);
                }
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ArrayOwnersBindAsDesktopDoes(string name, FinalWasmOptimization optimization)
    {
        var (source, count) = Programs[name];
        runner.Run(new("UnsafeAccessorArrayOwner" + name + optimization, "UnsafeAccessorArrayOwner", Prelude + source,
            [.. Enumerable.Range(0, count)])
        {
            AllowUnsafe = true,
            ExpectedReturnValue = 1,
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });
    }

    // Where desktop's constructor accessor makes another type than it names, NetWasm makes the type named. CoreCLR
    // shares an array constructor between reference element types, so its accessor makes object[] (or object[,]) for
    // a name such as "C1[]", and the __Canon form it shares between a generic accessor's reference instantiations has
    // no jagged constructor. For string[], C1[] and string[,] declared directly, what it makes varies with how the JIT
    // compiles the call: object[] or the declared type. It also makes a
    // single-dimensional array for a zero-bound rank-one array, as its newobj does. Run states what NetWasm makes;
    // RunDesktop what desktop makes.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ConstructorsMakeTheArrayTypeNamed(FinalWasmOptimization optimization) =>
        runner.Run(new("UnsafeAccessorArrayOwnerNamed" + optimization, "UnsafeAccessorArrayOwner", Prelude + Named,
            [.. Enumerable.Range(0, 13)])
        {
            AllowUnsafe = true,
            ExpectedReturnValue = 1,
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.O0,
            DesktopEntryMethod = "RunDesktop",
        });

    private const string Prelude = """
        using System;
        using System.Runtime.CompilerServices;
        namespace UnsafeAccessorArrayOwner;

        public sealed class C1 { }
        public struct S1 { public int V; }

        public static partial class EntryPoint
        {
            public static int Trace() => 0;

            // 1 when the action throws exactly T; otherwise 2, or a value that names the exception thrown instead.
            private static int Throws<T>(Action action) where T : Exception
            {
                try
                {
                    action();
                    return 2;
                }
                catch (Exception exception) when (exception.GetType() == typeof(T))
                {
                    return 1;
                }
                catch (Exception exception)
                {
                    return exception switch
                    {
                        InvalidCastException => 11,
                        NotSupportedException => 12,
                        BadImageFormatException => 13,
                        TypeLoadException => 14,
                        MissingMethodException => 16,
                        MissingFieldException => 24,
                        ArgumentException => 15,
                        InvalidProgramException => 17,
                        NullReferenceException => 18,
                        OverflowException => 22,
                        _ => 19,
                    };
                }
            }

            private static int All(params bool[] checks)
            {
                for (var index = 0; index < checks.Length; index++)
                {
                    if (!checks[index]) return 100 + index;
                }
                return 1;
            }
        }
        """;

    private static readonly Dictionary<string, (string Source, int Inputs)> Programs = new()
    {
        ["Members"] = ("""
            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Get")]
                private static extern int Get2D(int[,] a, int i, int j);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Set")]
                private static extern void Set2D(int[,] a, int i, int j, int v);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Address")]
                private static extern ref int Address2D(int[,] a, int i, int j);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Get")]
                private static extern int GetSz(int[] a, int i);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Set")]
                private static extern void SetSz(int[] a, int i, int v);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Address")]
                private static extern ref int AddressSz(int[] a, int i);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Get")]
                private static extern string GetSzString(string[] a, int i);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Get")]
                private static extern object GetSzNamed([UnsafeAccessorType("UnsafeAccessorArrayOwner.C1[]")] object a, int i);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Clone")]
                private static extern object CloneSz(int[] a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetLength")]
                private static extern int GetLength2D(int[,] a, int dimension);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ToString")]
                private static extern string ToStringOnArray(int[] a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetType")]
                private static extern Type GetTypeOnArray(int[] a);
                [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "Get")]
                private static extern int StaticGetSz(int[] a, int i);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Get")]
                private static extern int[] GetJagged(int[][] a, int i);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Get")]
                private static extern int Get3D(int[,,] a, int i, int j, int k);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Get")]
                private static extern int GetByRefReceiver(ref int[] a, int i);
                [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Length")]
                private static extern ref int LengthField(int[] a);
                [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Length")]
                private static extern ref int LengthFieldByRef(ref int[] a);
                [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "Empty")]
                private static extern ref int[] StaticFieldOnArray(int[] a);

                public static int Run(int input)
                {
                    var sz = new int[2];
                    var md = new int[2, 2];
                    return input switch
                    {
                        0 => Throws<MissingMethodException>(() => Get2D(md, 0, 0)),
                        1 => Throws<MissingMethodException>(() => Set2D(md, 0, 0, 1)),
                        2 => Throws<MissingMethodException>(() => Address2D(md, 0, 0)),
                        3 => Throws<MissingMethodException>(() => GetSz(sz, 0)),
                        4 => Throws<MissingMethodException>(() => SetSz(sz, 0, 1)),
                        5 => Throws<MissingMethodException>(() => AddressSz(sz, 0)),
                        6 => Throws<MissingMethodException>(() => GetSzString(new string[1], 0)),
                        7 => Throws<MissingMethodException>(() => GetSzNamed(new C1[1], 0)),
                        8 => Throws<MissingMethodException>(() => CloneSz(sz)),
                        9 => Throws<MissingMethodException>(() => GetLength2D(md, 0)),
                        10 => Throws<MissingMethodException>(() => ToStringOnArray(sz)),
                        11 => Throws<MissingMethodException>(() => GetTypeOnArray(sz)),
                        12 => Throws<MissingMethodException>(() => StaticGetSz(sz, 0)),
                        13 => Throws<MissingMethodException>(() => GetJagged(new int[1][], 0)),
                        14 => Throws<MissingMethodException>(() => Get3D(new int[1, 1, 1], 0, 0, 0)),
                        15 => Throws<MissingMethodException>(() => GetByRefReceiver(ref sz, 0)),
                        // A null receiver fails the same way: the member is missing before the call is made.
                        16 => Throws<MissingMethodException>(() => GetSz(null!, 0)),
                        17 => Throws<MissingFieldException>(() => LengthField(sz)),
                        18 => Throws<MissingFieldException>(() => LengthFieldByRef(ref sz)),
                        _ => Throws<MissingFieldException>(() => StaticFieldOnArray(sz)),
                    };
                }
            }
            """, 20),
        ["Constructors"] = ("""
            public static class Acc<T>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("!0[]")]
                public static extern object NewArray(int n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("!0[][]")]
                public static extern object NewJagged(int n, int m);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                public static extern T[] NewTyped(int n);
            }

            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[] NewSz(int n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern byte[] NewBytes(int n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern S1[] NewStructs(int n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern object[] NewObjects(int n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,] New2D(int a, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,] New2DBounds(int lowerA, int a, int lowerB, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,,] New3D(int a, int b, int c);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,,] New3DBounds(int la, int a, int lb, int b, int lc, int c);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][] NewJagged(int n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][] NewJagged2(int n, int m);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern C1[][] NewC1Jagged2(int n, int m);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][][] NewJagged3x1(int a);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][][] NewJagged3x2(int a, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][][] NewJagged3x3(int a, int b, int c);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,][] NewMdOfSz2(int a, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,][] NewMdOfSz4(int la, int a, int lb, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][][,] NewSzSzOfMd2(int a, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern S1[][] NewStructJagged2(int n, int m);
                // Constructors arrays lack.
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[] NewSzTwo(int a, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[] NewSzNone();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[] NewSzLong(long n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[] NewSzUnsigned(uint n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,] New2DThree(int a, int b, int c);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,,] New3DFour(int a, int b, int c, int d);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][][] NewJagged3x4(int a, int b, int c, int d);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][,] NewSzOfMd2(int a, int b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][,] NewSzOfMd3(int a, int b, int c);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,][] NewMdOfSz3(int a, int b, int c);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[,][] NewMdOfSz5(int a, int b, int c, int d, int e);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern int[][][,] NewSzSzOfMd3(int a, int b, int c);
                // Declarations the CLR rejects.
                [UnsafeAccessor(UnsafeAccessorKind.Constructor, Name = "x")]
                private static extern int[] NewSzNamed(int n);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern ref int[] NewSzByRef(int n);

                public static int Run(int input)
                {
                    switch (input)
                    {
                        case 0: { var a = NewSz(3); return All(a.GetType() == typeof(int[]), a.Length == 3); }
                        case 1: return Throws<OverflowException>(() => NewSz(-1));
                        case 2: { var a = NewBytes(4); return All(a.GetType() == typeof(byte[]), a.Length == 4); }
                        case 3: { var a = NewStructs(2); return All(a.GetType() == typeof(S1[]), a.Length == 2); }
                        case 4:
                        {
                            var a = NewObjects(2);
                            a[0] = "text";
                            a[1] = 5;
                            return All(a.GetType() == typeof(object[]), a.Length == 2);
                        }
                        case 5: { var a = New2D(2, 3); return All(a.GetType() == typeof(int[,]), a.Length == 6, a.GetLength(1) == 3); }
                        case 6:
                        {
                            var a = New2DBounds(1, 2, 5, 3);
                            return All(a.GetLowerBound(0) == 1, a.GetLowerBound(1) == 5, a.GetLength(0) == 2, a.GetLength(1) == 3);
                        }
                        case 7: return Throws<OverflowException>(() => New2D(2, -1));
                        case 8: return Throws<OverflowException>(() => New2DBounds(0, -1, 0, 2));
                        case 9: { var a = New3D(2, 3, 4); return All(a.GetType() == typeof(int[,,]), a.Length == 24); }
                        case 10:
                        {
                            var a = New3DBounds(1, 2, 3, 4, 5, 6);
                            return All(a.GetLowerBound(0) == 1, a.GetLowerBound(1) == 3, a.GetLowerBound(2) == 5, a.Length == 48);
                        }
                        case 11: { var a = NewJagged(2); return All(a.GetType() == typeof(int[][]), a.Length == 2, a[0] == null, a[1] == null); }
                        case 12:
                        {
                            var a = NewJagged2(2, 3);
                            return All(a.Length == 2, a[0].Length == 3, a[1].Length == 3, a[0] != a[1], a[1].GetType() == typeof(int[]));
                        }
                        case 13:
                        {
                            var a = NewC1Jagged2(2, 3);
                            return All(a.GetType() == typeof(C1[][]), a[0].GetType() == typeof(C1[]), a[1].Length == 3);
                        }
                        case 14: { var a = NewJagged3x1(2); return All(a.Length == 2, a[0] == null); }
                        case 15: { var a = NewJagged3x2(2, 3); return All(a.Length == 2, a[1].Length == 3, a[1][2] == null); }
                        case 16: { var a = NewJagged3x3(2, 3, 4); return All(a[1][2].Length == 4, a[0][0] != a[0][1]); }
                        case 17: { var a = NewMdOfSz2(2, 3); return All(a.GetType() == typeof(int[,][]), a.Length == 6, a[1, 2] == null); }
                        case 18: { var a = NewMdOfSz4(1, 2, 3, 4); return All(a.GetLowerBound(1) == 3, a.Length == 8); }
                        case 19:
                        {
                            var a = NewSzSzOfMd2(2, 3);
                            return All(a.GetType() == typeof(int[][][,]), a[1].GetType() == typeof(int[][,]), a[1].Length == 3, a[1][0] == null);
                        }
                        case 20: { var a = NewStructJagged2(2, 1); return All(a.GetType() == typeof(S1[][]), a[0][0].V == 0); }
                        // Lengths past a zero-length level are never read; a negative one read fails.
                        case 21: return All(NewJagged2(0, -1).Length == 0, NewJagged3x2(0, -5).Length == 0);
                        case 22: return Throws<OverflowException>(() => NewJagged2(-1, 2));
                        case 23: return Throws<OverflowException>(() => NewJagged2(2, -1));
                        case 24: return Throws<OverflowException>(() => NewJagged3x3(1, 1, -1));
                        case 25: return Throws<MissingMethodException>(() => NewSzTwo(1, 2));
                        case 26: return Throws<MissingMethodException>(() => NewSzNone());
                        case 27: return Throws<MissingMethodException>(() => NewSzLong(1));
                        case 28: return Throws<MissingMethodException>(() => NewSzUnsigned(1));
                        case 29: return Throws<MissingMethodException>(() => New2DThree(1, 2, 3));
                        case 30: return Throws<MissingMethodException>(() => New3DFour(1, 2, 3, 4));
                        case 31: return Throws<MissingMethodException>(() => NewJagged3x4(1, 2, 3, 4));
                        case 32: return Throws<MissingMethodException>(() => NewSzOfMd2(1, 2));
                        case 33: return Throws<MissingMethodException>(() => NewSzOfMd3(1, 2, 3));
                        case 34: return Throws<MissingMethodException>(() => NewMdOfSz3(1, 2, 3));
                        case 35: return Throws<MissingMethodException>(() => NewMdOfSz5(1, 2, 3, 4, 5));
                        case 36: return Throws<MissingMethodException>(() => NewSzSzOfMd3(1, 2, 3));
                        case 37: return Throws<BadImageFormatException>(() => NewSzNamed(1));
                        case 38: return Throws<BadImageFormatException>(() => NewSzByRef(1));
                        // A generic accessor's own type parameter, as an element of a value type.
                        case 39: { var a = Acc<int>.NewArray(2); return All(a.GetType() == typeof(int[]), ((int[])a).Length == 2); }
                        case 40: { var a = Acc<S1>.NewArray(2); return All(a.GetType() == typeof(S1[])); }
                        case 41:
                        {
                            var a = (int[][])Acc<int>.NewJagged(2, 3);
                            return All(a.GetType() == typeof(int[][]), a[1].Length == 3);
                        }
                        case 42: { var a = Acc<S1>.NewJagged(1, 2); return All(a.GetType() == typeof(S1[][]), ((S1[][])a)[0].Length == 2); }
                        default: { var a = Acc<int>.NewTyped(2); return All(a.GetType() == typeof(int[]), a.Length == 2); }
                    }
                }
            }
            """, 44),
    };

    private const string Named = """
        public sealed class Gen<T> { private Gen() { } }

        public static class Acc<T>
        {
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("!0[]")]
            public static extern object NewArray(int n);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("!0[][]")]
            public static extern object NewJagged(int n, int m);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("UnsafeAccessorArrayOwner.Gen`1[[!0]][]")]
            public static extern object NewGenericArray(int n);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("UnsafeAccessorArrayOwner.Gen`1[[!0]][,]")]
            public static extern object NewGeneric2D(int a, int b);
        }

        public static partial class EntryPoint
        {
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            private static extern string[] NewStrings(int n);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            private static extern C1[] NewC1s(int n);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("UnsafeAccessorArrayOwner.C1[]")]
            private static extern object NewC1sByName(int n);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            private static extern string[,] NewStrings2D(int a, int b);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            private static extern int[][,] NewSzOfMd(int n);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("System.Int32[*]")]
            private static extern object NewRankOne(int n);
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("System.Int32[*]")]
            private static extern object NewRankOneBounded(int lower, int n);

            private static bool StoreFails(object[] array, object value)
            {
                try
                {
                    array[0] = value;
                    return false;
                }
                catch (ArrayTypeMismatchException)
                {
                    return true;
                }
            }

            public static int Run(int input) => input switch
            {
                0 => All(NewStrings(2).GetType() == typeof(string[]), StoreFails(NewStrings(1), 5)),
                1 => All(NewC1s(2).GetType() == typeof(C1[]), StoreFails(NewC1s(1), "text")),
                2 => All(NewC1sByName(2).GetType() == typeof(C1[])),
                3 => All(NewStrings2D(2, 2).GetType() == typeof(string[,])),
                4 => All(NewSzOfMd(2).GetType() == typeof(int[][,])),
                5 => All(Acc<string>.NewArray(2).GetType() == typeof(string[])),
                6 => All(Acc<C1>.NewArray(2).GetType() == typeof(C1[])),
                7 => All(Acc<string>.NewJagged(2, 3) is string[][] { Length: 2 } jagged && jagged[1].Length == 3),
                8 => All(Acc<int>.NewGenericArray(2).GetType() == typeof(Gen<int>[])),
                9 => All(Acc<int>.NewGeneric2D(2, 2).GetType() == typeof(Gen<int>[,])),
                10 => All(NewRankOne(3) is Array { Rank: 1 } rankOne and not int[] && rankOne.Length == 3),
                11 => All(NewRankOneBounded(5, 3) is Array { Rank: 1 } bounded and not int[] && bounded.GetLowerBound(0) == 5),
                _ => All(Acc<int>.NewArray(1).GetType() == typeof(int[])),
            };

            private static bool SharedOrDeclared(object[] array, Type declared, object stored) =>
                array.GetType() == typeof(object[]) ? !StoreFails(array, stored) : array.GetType() == declared && StoreFails(array, stored);

            public static int RunDesktop(int input) => input switch
            {
                0 => All(SharedOrDeclared(NewStrings(1), typeof(string[]), 5)),
                1 => All(SharedOrDeclared(NewC1s(1), typeof(C1[]), "text")),
                2 => All(NewC1sByName(2).GetType() == typeof(object[])),
                3 => All(NewStrings2D(2, 2).GetType() is var type && (type == typeof(object[,]) || type == typeof(string[,]))),
                4 => All(NewSzOfMd(2).GetType() == typeof(object[])),
                5 => All(Acc<string>.NewArray(2).GetType() == typeof(object[])),
                6 => All(Acc<C1>.NewArray(2).GetType() == typeof(object[])),
                7 => Throws<MissingMethodException>(() => Acc<string>.NewJagged(2, 3)),
                8 => All(Acc<int>.NewGenericArray(2).GetType() == typeof(object[])),
                9 => All(Acc<int>.NewGeneric2D(2, 2).GetType() == typeof(object[,])),
                10 => All(NewRankOne(3) is int[] { Length: 3 }),
                11 => All(NewRankOneBounded(5, 3) is Array { Rank: 1 } bounded and not int[] && bounded.GetLowerBound(0) == 5),
                _ => All(Acc<int>.NewArray(1).GetType() == typeof(int[])),
            };
        }
        """;
}
