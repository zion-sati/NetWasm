// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Generic UnsafeAccessorTypeAttribute names, which the CLR resolves as Type.GetType does with the accessor's generic
// parameters in scope (TypeNameResolver, unsafeaccessors.cpp): "!N" and "!!N" name the accessor's class and method
// type parameters, a constructed name instantiates its definition as MakeGenericType does, with its checks and their
// order, and a bare definition names its instantiation over the accessor's class type parameters. Every scenario
// returns 1 when it behaves as desktop .NET 11 does, at every preset.
public sealed class UnsafeAccessorTypeGenericNameTests(CorrectnessTestRunner runner)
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
    public void GenericNamesBindAsDesktopDoes(string name, FinalWasmOptimization optimization)
    {
        var (source, count) = Programs[name];
        runner.Run(new("UnsafeAccessorGenericName" + name + optimization, "UAGen", Prelude + source,
            [.. Enumerable.Range(0, count)])
        {
            AllowUnsafe = true,
            ExpectedReturnValue = 1,
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });
    }

    // A translated return value named by a type parameter that the instantiation makes a value type: desktop's
    // accessor returns the value's bits as the object reference (here null, so the call that uses it throws
    // NullReferenceException), which is undefined; NetWasm throws PlatformNotSupportedException at the call. Run
    // states what NetWasm does; RunDesktop what desktop does.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AValueTypeReturnedThroughATypeParameterIsUndefined(FinalWasmOptimization optimization) =>
        runner.Run(new("UnsafeAccessorGenericNameUndefined" + optimization, "UAGen", Prelude + Undefined, [0, 1])
        {
            AllowUnsafe = true,
            ExpectedReturnValue = 1,
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.O0,
            DesktopEntryMethod = "RunDesktop",
        });

    private const string Prelude = """
        #pragma warning disable CS0169, CS0414, CS8618
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace UAGen;

        public sealed class C1 { }
        public class Class2 { }
        public struct S1 { public int V; }
        public struct VGen<T> { private int M() => 1; }

        public sealed class Gen<T>
        {
            private T _value;
            private static int s_count = 5;
            private Gen() { }
            private Gen(T v) { _value = v; }
            private List<T> M1() => new List<T>();
            private List<U> M2<U>() => new List<U>();
            private List<int> M3() => new List<int> { 1, 2, 3 };
            private List<Class2> M4() => new List<Class2> { new Class2() };
            private bool M5<V, W>(List<T> a, List<V> b, List<W> c, List<Class2> d) where W : T => true;
            private Type M6<X>(Dictionary<X, int> a) where X : notnull => typeof(Dictionary<X, int>);
            private Type M7<Y>(Dictionary<int, Y> a) => typeof(Dictionary<int, Y>);
            private Z M8<Z>() where Z : class, new() => new Z();
            private bool M9<A>(List<List<A>> a, List<A[,,]> b, List<List<T[][,]>> c) => true;
            private string MT(T x) => "MT " + x;
            private static string SM(T x) => "SM " + x;
            private string MArr(Gen<T>[] a) => "MArr " + a.Length;
            private string MMd(Gen<T>[,] a) => "MMd " + a.Length;
            private string MDeep(List<Gen<T>[]>[] a) => "MDeep " + a.Length;
            private string MVA(T[] a) => "MVA " + a.Length;
            private T MV() => _value;
            private string MTR(ref T x) => "MTR " + x;
            private string MPair(Pair<T, string> p) => "MPair";
            private static string SMV(T x) => "SMV " + x;
            public T Held => _value;
            public sealed class Inner { private Inner() { } private string Hi() => typeof(T) == typeof(int) ? "inner int" : "inner other"; }
        }
        public sealed class Pair<A, B> { private Pair() { } }
        public sealed class Constrained<T> where T : struct { private Constrained() { } }
        public sealed class NewGen<T> where T : new() { private NewGen() { } }
        public sealed class ClassGen<T> where T : class { private ClassGen() { } }
        public sealed class BaseGen<T> where T : Class2 { private BaseGen() { } }
        public sealed class IfaceGen<T> where T : IComparable<T> { private IfaceGen() { } }
        public sealed class Plain { private Plain() { } private string M(List<int> a) => "Plain.M " + a.Count; }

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
                        ArgumentException => 15,
                        InvalidProgramException => 17,
                        NullReferenceException => 18,
                        System.IO.FileNotFoundException => 20,
                        InvalidOperationException => 23,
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
        ["Bindings"] = ("""
            public static class Acc<T>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!0]]")]
                public static extern object Create();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!0]]")]
                public static extern object CreateWith(T v);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[ !0]]")]
                public static extern object SpacedVariable();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!00]]")]
                public static extern object LeadingZero();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M1")]
                [return: UnsafeAccessorType("System.Collections.Generic.List`1[[!0]]")]
                public static extern object M1([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M2")]
                [return: UnsafeAccessorType("System.Collections.Generic.List`1[[!!0]]")]
                public static extern object M2<U>([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M3")]
                public static extern List<int> M3([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M4")]
                [return: UnsafeAccessorType("System.Collections.Generic.List`1[[UAGen.Class2]]")]
                public static extern object M4([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M5")]
                public static extern bool M5<V, W>([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object target,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[!0]]")] object a,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[!!0]]")] object b, List<W> c,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[UAGen.Class2]]")] object d) where W : T;
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M6")]
                public static extern Type M6<X>([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object target,
                    [UnsafeAccessorType("System.Collections.Generic.Dictionary`2[[!!0],[System.Int32]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M7")]
                public static extern Type M7<Y>([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object target,
                    [UnsafeAccessorType("System.Collections.Generic.Dictionary`2[[System.Int32],[!!0]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M8")]
                [return: UnsafeAccessorType("!!0")]
                public static extern object M8<Z>([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object target) where Z : class, new();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M9")]
                public static extern bool M9<A>([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object target,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[System.Collections.Generic.List`1[[!!0]]]]")] object a,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[!!0[,,]]]")] object b,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[System.Collections.Generic.List`1[[!0[,][]]]]]")] object c);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string MT([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g, T x);
                [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "SM")]
                public static extern string SM([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g, T x);
                [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_value")]
                public static extern ref T Value([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g);
                [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "s_count")]
                public static extern ref int Count([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MArr")]
                public static extern string MArr([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("UAGen.Gen`1[[!0]][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MMd")]
                public static extern string MMd([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("UAGen.Gen`1[[!0]][,]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MDeep")]
                public static extern string MDeep([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[UAGen.Gen`1[[!0]][]]][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MVA")]
                public static extern string MVA([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("!0[]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MV")]
                [return: UnsafeAccessorType("!0")]
                public static extern object MV([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1+Inner[[!0]]")]
                public static extern object CreateInner();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Hi")]
                public static extern string Hi([UnsafeAccessorType("UAGen.Gen`1+Inner[[!0]]")] object inner);
                // A definition without arguments: its instantiation over the accessor's own type parameters.
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1")]
                public static extern object CreateOpen();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M1")]
                [return: UnsafeAccessorType("System.Collections.Generic.List`1[[!0]]")]
                public static extern object M1OpenReceiver([UnsafeAccessorType("UAGen.Gen`1")] object a);
            }

            public static class Acc2<T1, T2>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2[[!1],[!0]]")]
                public static extern object Swapped();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2")]
                public static extern object OpenPair();
            }

            public static class StructAcc<T> where T : struct
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Constrained`1[[!0]]")]
                public static extern object Create();
            }

            public static class ClassAcc<T> where T : class
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.ClassGen`1[[!0]]")]
                public static extern object Create();
            }

            public static class NewAcc<T> where T : new()
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.NewGen`1[[!0]]")]
                public static extern object Create();
            }

            public static class BaseAcc<T> where T : Class2
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.BaseGen`1[[!0]]")]
                public static extern object Create();
            }

            public static class InterfaceAcc<T> where T : IComparable<T>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.IfaceGen`1[[!0]]")]
                public static extern object Create();
            }

            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern string PlainList([UnsafeAccessorType("UAGen.Plain")] object p,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[System.Int32]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern Plain NewPlain();

                public static int Run(int input)
                {
                    var g = Acc<int>.Create();
                    switch (input)
                    {
                        case 0: return All(g is Gen<int> { Held: 0 }, Acc<string>.Create() is Gen<string> { Held: null });
                        case 1: return All(Acc<int>.CreateWith(5) is Gen<int> { Held: 5 }, Acc<string>.CreateWith("s") is Gen<string> { Held: "s" });
                        case 2: return All(Acc<int>.SpacedVariable() is Gen<int>, Acc<int>.LeadingZero() is Gen<int>);
                        case 3: return All(Acc<int>.M1(g) is List<int>, Acc<string>.M1(Acc<string>.Create()) is List<string>);
                        case 4: return All(Acc<int>.M2<double>(g) is List<double>);
                        case 5: return All(Acc<int>.M3(g).Count == 3);
                        case 6: return All(Acc<int>.M4(g) is List<Class2> { Count: 1 });
                        case 7: return All(Acc<int>.M5<string, int>(g, new List<int>(), new List<string>(), new List<int>(), new List<Class2>()));
                        case 8:
                            return All(Acc<int>.M6<double>(g, new Dictionary<double, int>()) == typeof(Dictionary<double, int>),
                                Acc<int>.M7<string>(g, new Dictionary<int, string>()) == typeof(Dictionary<int, string>));
                        case 9: return All(Acc<int>.M8<Class2>(g) is Class2);
                        case 10:
                            return All(Acc<int>.M9<string>(g, new List<List<string>>(), new List<string[,,]>(),
                                new List<List<int[][,]>>()));
                        case 11: return All(Acc<int>.MT(g, 5) == "MT 5", Acc<int>.SM(g, 6) == "SM 6");
                        case 12:
                        {
                            var held = Acc<int>.CreateWith(4);
                            Acc<int>.Value(held)++;
                            return All(held is Gen<int> { Held: 5 }, Acc<int>.Count(g) == 5);
                        }
                        case 13: return All(Acc<int>.MArr(g, new Gen<int>[2]) == "MArr 2", Acc<int>.MMd(g, new Gen<int>[2, 3]) == "MMd 6");
                        case 14: return All(Acc<int>.MDeep(g, new List<Gen<int>[]>[4]) == "MDeep 4", Acc<int>.MVA(g, new int[3]) == "MVA 3");
                        case 15: return All(Acc<string>.MV(Acc<string>.CreateWith("v")) is "v");
                        case 16: return All(Acc<int>.Hi(Acc<int>.CreateInner()) == "inner int");
                        case 17: return All(Acc<int>.CreateOpen() is Gen<int>, Acc<int>.M1OpenReceiver(g) is List<int>);
                        case 18: return All(Acc2<int, string>.Swapped() is Pair<string, int>, Acc2<int, string>.OpenPair() is Pair<int, string>);
                        case 19: return All(StructAcc<int>.Create() is Constrained<int>, ClassAcc<string>.Create() is ClassGen<string>);
                        case 20: return All(NewAcc<Class2>.Create() is NewGen<Class2>, BaseAcc<Class2>.Create() is BaseGen<Class2>);
                        case 21: return All(InterfaceAcc<string>.Create() is IfaceGen<string>);
                        default: return All(PlainList(NewPlain(), new List<int> { 1, 2 }) == "Plain.M 2");
                    }
                }
            }
            """, 23),
        ["Variables"] = ("""
            public static class Acc<T>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!-0]]")]
                public static extern object SignedIndex();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!+0]]")]
                public static extern object PlusIndex();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!-1]]")]
                public static extern object NegativeIndex();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!1]]")]
                public static extern object IndexPastTheEnd();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!]]")]
                public static extern object BangOnly();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!!]]")]
                public static extern object BangBangOnly();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!x]]")]
                public static extern object NotANumber();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!!0]]")]
                public static extern object MethodVariableInANonGenericMethod();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!!1]]")]
                public static extern object MethodVariablePastTheEnd<U>();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!0, System.Private.CoreLib]]")]
                public static extern object QualifiedVariable();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!4294967295]]")]
                public static extern object LargestIndex();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!4294967296]]")]
                public static extern object OverflowingIndex();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!!0]]")]
                public static extern object MethodVariableOnAConstructor<U>();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string VariableParameter([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("!0")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string VariableByRefOnAValueParameter([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("!0&")] ref object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MTR")]
                public static extern string VariableByRef([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("!0&")] ref object x);
                [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "SMV")]
                public static extern string StaticVariableParameter([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("!0")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MissingOne")]
                public static extern string MissingWithVariable([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("!0")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M1")]
                [return: UnsafeAccessorType("System.Collections.Generic.List`1[[!0]]")]
                public static extern object M1([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M4")]
                [return: UnsafeAccessorType("System.Collections.Generic.List`1[[System.Object]]")]
                public static extern object M4WithAnotherArgument([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M5")]
                public static extern bool M5WithoutTheConstraint<V, W>([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object target,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[!0]]")] object a,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[!!0]]")] object b, List<W> c,
                    [UnsafeAccessorType("System.Collections.Generic.List`1[[UAGen.Class2]]")] object d);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MArr")]
                public static extern string MArr([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("UAGen.Gen`1[[!0]][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!0]]")]
                public static extern object Create();
                // Type.GetType reads "!N" from the outermost name and ignores the names nested in it.
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!0+Inner]]")]
                public static extern object NestedInAVariable();
            }

            public static class Acc2<T1, T2>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2[[!!1],[!0]]")]
                public static extern object MethodAndClassVariables<M0, M1>();
            }

            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!0]]")]
                private static extern object ClassVariableInANonGenericClass();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!!0]]")]
                private static extern object MethodVariableInANonGenericClass<Q>();

                public static int Run(int input)
                {
                    object boxed = 5;
                    var g = Acc<int>.Create();
                    return input switch
                    {
                        0 => Throws<TypeLoadException>(() => Acc<int>.SignedIndex()),
                        1 => Throws<TypeLoadException>(() => Acc<int>.PlusIndex()),
                        2 => Throws<TypeLoadException>(() => Acc<int>.NegativeIndex()),
                        3 => Throws<TypeLoadException>(() => Acc<int>.IndexPastTheEnd()),
                        4 => Throws<TypeLoadException>(() => Acc<int>.BangOnly()),
                        5 => Throws<TypeLoadException>(() => Acc<int>.BangBangOnly()),
                        6 => Throws<TypeLoadException>(() => Acc<int>.NotANumber()),
                        7 => Throws<TypeLoadException>(() => Acc<int>.MethodVariableInANonGenericMethod()),
                        8 => Throws<TypeLoadException>(() => Acc<int>.MethodVariablePastTheEnd<int>()),
                        9 => Throws<TypeLoadException>(() => Acc<int>.QualifiedVariable()),
                        10 => Throws<TypeLoadException>(() => Acc<int>.LargestIndex()),
                        11 => Throws<TypeLoadException>(() => Acc<int>.OverflowingIndex()),
                        12 => Throws<TypeLoadException>(() => ClassVariableInANonGenericClass()),
                        13 => Throws<MissingMethodException>(() => Acc<int>.MethodVariableOnAConstructor<int>()),
                        14 => Throws<MissingMethodException>(() => MethodVariableInANonGenericClass<int>()),
                        15 => Throws<InvalidProgramException>(() => Acc<int>.VariableParameter(g, boxed)),
                        16 => Throws<InvalidProgramException>(() => Acc<string>.VariableParameter(Acc<string>.Create(), "s")),
                        17 => Throws<MissingMethodException>(() => Acc<int>.VariableByRefOnAValueParameter(g, ref boxed)),
                        18 => Throws<InvalidProgramException>(() => Acc<int>.VariableByRef(g, ref boxed)),
                        19 => Throws<InvalidProgramException>(() => Acc<string>.StaticVariableParameter(null!, "q")),
                        20 => Throws<MissingMethodException>(() => Acc<string>.MissingWithVariable(null!, "q")),
                        21 => Throws<InvalidCastException>(() => Acc<int>.M1(Acc<string>.Create())),
                        22 => Throws<MissingMethodException>(() => Acc<int>.M4WithAnotherArgument(g)),
                        23 => Throws<InvalidProgramException>(() => Acc<int>.M5WithoutTheConstraint<string, int>(g, null!, null!, null!, null!)),
                        24 => Throws<InvalidCastException>(() => Acc<int>.MArr(g, new object[1])),
                        25 => Throws<MissingMethodException>(() => Acc2<int, string>.MethodAndClassVariables<int, int>()),
                        _ => All(Acc<int>.NestedInAVariable() is Gen<int>),
                    };
                }
            }
            """, 27),
        ["Instantiations"] = ("""
            public static class Acc<T>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2[[!0]]")]
                public static extern object TooFewArguments();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[!0],[!0]]")]
                public static extern object TooManyArguments();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Plain[[!0]]")]
                public static extern object ArgumentsForANonGenericType();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Plain[[UAGen.Nope]]")]
                public static extern object NonGenericTypeThenMissingArgument();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2[[!0],[System.String]]")]
                public static extern object ArityOfTheAccessorsClass();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                public static extern int ValueTypeOwner([UnsafeAccessorType("UAGen.VGen`1[[!0]]")] object v);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[System.Span`1[[System.Int32]]]]")]
                public static extern object ByRefLikeArgument();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[System.Void]]")]
                public static extern object VoidArgument();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Constrained`1[[System.Object],[System.Int32&]]")]
                public static extern object ArityBeforeByRef();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2[[System.Int32&],[UAGen.Nope]]")]
                public static extern object ByRefThenMissingArgument();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2[[System.Object],[System.Int32&]]")]
                public static extern object ByRefAfterAGoodArgument();
                // A bare definition is instantiated over the accessor's class type parameters: one it lacks makes no type.
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2")]
                public static extern object DefinitionWithMoreParameters();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string DefinitionWithMoreParametersAsTheReceiver([UnsafeAccessorType("UAGen.Pair`2")] object p, object x);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Pair`2")]
                public static extern object DefinitionThenMissingType([UnsafeAccessorType("UAGen.Nope")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string MissingTypeThenDefinition([UnsafeAccessorType("UAGen.Nope")] object g,
                    [UnsafeAccessorType("UAGen.Pair`2")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string DefinitionThenValueType([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("UAGen.Pair`2")] object x, [UnsafeAccessorType("UAGen.S1")] object y);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "NoSuch")]
                public static extern string DefinitionAsAMissingMethodsParameter([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("UAGen.Pair`2")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MPair")]
                public static extern string DefinitionAsAParameter([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("UAGen.Pair`2")] object x);
                // The type parameter itself as the owner.
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("!0")]
                public static extern object ConstructVariable();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ToString")]
                public static extern string VariableReceiver([UnsafeAccessorType("!0")] object o);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                public static extern T ConstructTypeParameter();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ToString")]
                public static extern string TypeParameterReceiver(T o);
            }

            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1")]
                private static extern object DefinitionInANonGenericClass();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1")]
                private static extern object DefinitionInAGenericMethod<Q>();
                // A closed generic owner in a class without type parameters: a constructor is found and then fails the
                // check that the accessor's class has the owner's type parameters. A method's signature is compared
                // uninstantiated, so List<int> does not match the target's List<T> and no method is found.
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[System.Int32]]")]
                private static extern object ClosedInANonGenericClass();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[System.Int32[]]]")]
                private static extern object ClosedOverAnArrayInANonGenericClass();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[UAGen.Gen`1[[System.String]]]]")]
                private static extern object NestedClosedInANonGenericClass();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M1")]
                [return: UnsafeAccessorType("System.Collections.Generic.List`1[[System.Int32]]")]
                private static extern object ClosedReceiverInANonGenericClass([UnsafeAccessorType("UAGen.Gen`1[[System.Int32]]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[System.Int32&]]")]
                private static extern object ByRefArgument();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[System.Int32*]]")]
                private static extern object PointerArgument();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[UAGen.Nope]]")]
                private static extern object MissingArgument();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Gen`1[[UAGen.Nope, NoSuchAssembly]]")]
                private static extern object ArgumentFromAMissingAssembly();

                public static int Run(int input)
                {
                    object v = default(VGen<int>);
                    return input switch
                    {
                        0 => Throws<ArgumentException>(() => Acc<int>.TooFewArguments()),
                        1 => Throws<ArgumentException>(() => Acc<int>.TooManyArguments()),
                        2 => Throws<InvalidOperationException>(() => Acc<int>.ArgumentsForANonGenericType()),
                        3 => Throws<TypeLoadException>(() => Acc<int>.NonGenericTypeThenMissingArgument()),
                        4 => Throws<InvalidProgramException>(() => Acc<int>.ArityOfTheAccessorsClass()),
                        5 => Throws<NotSupportedException>(() => Acc<int>.ValueTypeOwner(v)),
                        6 => Throws<ArgumentException>(() => Acc<int>.ByRefLikeArgument()),
                        7 => Throws<ArgumentException>(() => Acc<int>.VoidArgument()),
                        8 => Throws<ArgumentException>(() => Acc<int>.ArityBeforeByRef()),
                        9 => Throws<TypeLoadException>(() => Acc<int>.ByRefThenMissingArgument()),
                        10 => Throws<ArgumentException>(() => Acc<int>.ByRefAfterAGoodArgument()),
                        11 => Throws<BadImageFormatException>(() => Acc<int>.DefinitionWithMoreParameters()),
                        12 => Throws<BadImageFormatException>(() => Acc<int>.DefinitionWithMoreParametersAsTheReceiver(null!, null!)),
                        13 => Throws<TypeLoadException>(() => Acc<int>.DefinitionThenMissingType(null!)),
                        14 => Throws<TypeLoadException>(() => Acc<int>.MissingTypeThenDefinition(null!, null!)),
                        15 => Throws<NotSupportedException>(() => Acc<int>.DefinitionThenValueType(null!, null!, null!)),
                        16 => Throws<MissingMethodException>(() => Acc<int>.DefinitionAsAMissingMethodsParameter(null!, null!)),
                        17 => Throws<MissingMethodException>(() => Acc<int>.DefinitionAsAParameter(null!, null!)),
                        18 => Throws<BadImageFormatException>(() => DefinitionInANonGenericClass()),
                        19 => Throws<BadImageFormatException>(() => DefinitionInAGenericMethod<int>()),
                        20 => Throws<InvalidProgramException>(() => ClosedInANonGenericClass()),
                        21 => Throws<InvalidProgramException>(() => ClosedOverAnArrayInANonGenericClass()),
                        22 => Throws<InvalidProgramException>(() => NestedClosedInANonGenericClass()),
                        23 => Throws<MissingMethodException>(() => ClosedReceiverInANonGenericClass(null!)),
                        24 => Throws<ArgumentException>(() => ByRefArgument()),
                        25 => Throws<ArgumentException>(() => PointerArgument()),
                        26 => Throws<TypeLoadException>(() => MissingArgument()),
                        27 => Throws<System.IO.FileNotFoundException>(() => ArgumentFromAMissingAssembly()),
                        28 => All(Throws<MissingMethodException>(() => Acc<Class2>.ConstructVariable()) == 1,
                            Throws<MissingMethodException>(() => Acc<int>.ConstructVariable()) == 1,
                            Throws<MissingMethodException>(() => Acc<S1>.ConstructVariable()) == 1),
                        29 => Throws<BadImageFormatException>(() => Acc<Class2>.VariableReceiver(new Class2())),
                        30 => All(Throws<MissingMethodException>(() => Acc<Class2>.ConstructTypeParameter()) == 1,
                            Throws<MissingMethodException>(() => Acc<int>.ConstructTypeParameter()) == 1),
                        _ => Throws<BadImageFormatException>(() => Acc<Class2>.TypeParameterReceiver(new Class2())),
                    };
                }
            }
            """, 32),
        ["Constraints"] = ("""
            public static class Acc<T>
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Constrained`1[[!0]]")]
                public static extern object StructConstraintOnAVariable();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Constrained`1[[System.Object]]")]
                public static extern object StructConstraintOnAClass();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Constrained`1[[System.Int32]]")]
                public static extern object StructConstraintMetButNotByTheAccessor();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.NewGen`1[[!0]]")]
                public static extern object NewConstraintOnAVariable();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.ClassGen`1[[!0]]")]
                public static extern object ClassConstraintOnAVariable();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.ClassGen`1[[System.Int32]]")]
                public static extern object ClassConstraintOnAValueType();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.BaseGen`1[[!0]]")]
                public static extern object BaseConstraintOnAVariable();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.BaseGen`1[[UAGen.C1]]")]
                public static extern object BaseConstraintOnAnotherClass();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.IfaceGen`1[[UAGen.C1]]")]
                public static extern object InterfaceConstraintNotImplemented();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.IfaceGen`1[[System.String]]")]
                public static extern object InterfaceConstraintMetButNotByTheAccessor();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.NewGen`1[[System.String]]")]
                public static extern object NewConstraintOnAClassWithoutOne();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UAGen.Constrained`1[[System.Nullable`1[[System.Int32]]]]")]
                public static extern object StructConstraintOnNullable();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string ConstraintOnAParameter([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g,
                    [UnsafeAccessorType("UAGen.Constrained`1[[System.Object]]")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string ConstraintAfterAMissingType([UnsafeAccessorType("UAGen.Nope")] object g,
                    [UnsafeAccessorType("UAGen.Constrained`1[[System.Object]]")] object x);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MT")]
                public static extern string ConstraintBeforeAMissingType([UnsafeAccessorType("UAGen.Constrained`1[[System.Object]]")] object g,
                    [UnsafeAccessorType("UAGen.Nope")] object x);
            }

            public static partial class EntryPoint
            {
                public static int Run(int input) => input switch
                {
                    0 => Throws<ArgumentException>(() => Acc<int>.StructConstraintOnAVariable()),
                    1 => Throws<ArgumentException>(() => Acc<int>.StructConstraintOnAClass()),
                    2 => Throws<InvalidProgramException>(() => Acc<int>.StructConstraintMetButNotByTheAccessor()),
                    3 => Throws<ArgumentException>(() => Acc<int>.NewConstraintOnAVariable()),
                    4 => Throws<ArgumentException>(() => Acc<string>.ClassConstraintOnAVariable()),
                    5 => Throws<ArgumentException>(() => Acc<int>.ClassConstraintOnAValueType()),
                    6 => Throws<ArgumentException>(() => Acc<Class2>.BaseConstraintOnAVariable()),
                    7 => Throws<ArgumentException>(() => Acc<Class2>.BaseConstraintOnAnotherClass()),
                    8 => Throws<ArgumentException>(() => Acc<C1>.InterfaceConstraintNotImplemented()),
                    9 => Throws<InvalidProgramException>(() => Acc<string>.InterfaceConstraintMetButNotByTheAccessor()),
                    10 => Throws<ArgumentException>(() => Acc<string>.NewConstraintOnAClassWithoutOne()),
                    11 => Throws<ArgumentException>(() => Acc<int>.StructConstraintOnNullable()),
                    12 => Throws<ArgumentException>(() => Acc<int>.ConstraintOnAParameter(null!, null!)),
                    13 => Throws<TypeLoadException>(() => Acc<int>.ConstraintAfterAMissingType(null!, null!)),
                    _ => Throws<ArgumentException>(() => Acc<int>.ConstraintBeforeAMissingType(null!, null!)),
                };
            }
            """, 15),
    };

    private const string Undefined = """
        public static class Acc<T>
        {
            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            [return: UnsafeAccessorType("UAGen.Gen`1[[!0]]")]
            public static extern object Create();
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MV")]
            [return: UnsafeAccessorType("!0")]
            public static extern object MV([UnsafeAccessorType("UAGen.Gen`1[[!0]]")] object g);
        }

        public static partial class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => Throws<PlatformNotSupportedException>(() => Acc<int>.MV(Acc<int>.Create())),
                _ => All(Acc<string>.MV(Acc<string>.Create()) is null),
            };

            public static int RunDesktop(int input) => input switch
            {
                0 => Throws<NullReferenceException>(() => Acc<int>.MV(Acc<int>.Create()).ToString()),
                _ => All(Acc<string>.MV(Acc<string>.Create()) is null),
            };
        }
        """;
}
