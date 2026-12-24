// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Which implementation an interface call runs, on classes and on structs, for instance and static methods: a type's own for
// the interface called, then one for an interface variance converts to it, then its base type's, then the most specific
// default one, each with the type arguments of the interface it is written for. The resolver once found no variant default
// implementation (the call trapped), looked for the exact interface on every base type first, and could not build a call on a
// struct whose implementation comes from an interface that derives from the one called.
public sealed class InterfaceImplementationCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void RunsTheImplementationDesktopRuns() =>
        runner.Run(new(
            "InterfaceImplementationCorpus",
            "NetWasm.Correctness.InterfaceImplementations",
            Source,
            [.. Enumerable.Range(0, 68)])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;

        namespace NetWasm.Correctness.InterfaceImplementations;

        public static class N { public static string Of<T>() => typeof(T) == typeof(string) ? "s" : typeof(T) == typeof(object) ? "o" : typeof(T) == typeof(Uri) ? "u" : typeof(T) == typeof(int) ? "i" : typeof(T) == typeof(Exception) ? "e" : typeof(T) == typeof(ArgumentException) ? "a" : "?"; }
        public interface IV<out T> { string M() => "own" + N.Of<T>(); static virtual string S() => "own" + N.Of<T>(); string A(); }
        public interface IW : IV<string> { string IV<string>.M() => "IW"; static string IV<string>.S() => "IW"; string IV<string>.A() => "IWa"; }
        public interface IW2 : IW { string IV<string>.M() => "IW2"; static string IV<string>.S() => "IW2"; }
        public interface IGW<out T> : IV<T> { string IV<T>.M() => "IGW" + N.Of<T>(); static string IV<T>.S() => "IGW" + N.Of<T>(); string IV<T>.A() => "IGWa" + N.Of<T>(); }
        public class C1 : IW { }
        public class C2 : IW2 { }
        public class C3 : IV<string> { public string A() => "C3"; }
        public class C4 : IV<string>, IV<Uri> { string IV<string>.A() => "C4s"; string IV<Uri>.A() => "C4u"; }
        public class C5 : IV<Uri>, IV<string> { string IV<string>.A() => "C5s"; string IV<Uri>.A() => "C5u"; }
        public class C6 : IGW<string> { }
        public class C7 : IV<string>, IV<object> { string IV<string>.A() => "C7s"; string IV<object>.A() => "C7o"; }
        public class C8 : C3, IV<Uri> { string IV<Uri>.A() => "C8u"; }
        public class C9 : IW, IV<object> { string IV<object>.A() => "C9o"; }
        public class C10 : IGW<ArgumentException>, IV<string> { string IV<string>.A() => "C10s"; }
        public class C11 : C3, IV<string>, IV<Uri> { string IV<Uri>.A() => "C11u"; }
        public interface IL : IV<string> { string IV<string>.M() => "L"; static string IV<string>.S() => "L"; }
        public interface IR : IV<string> { string IV<string>.M() => "R"; static string IV<string>.S() => "R"; }
        public interface ILR : IL, IR { string IV<string>.M() => "LR"; static string IV<string>.S() => "LR"; }
        public class C12 : ILR { public string A() => "C12"; }
        public interface IA1<out T> { string A(); static abstract string S(); }
        public class E1 : IA1<object> { public virtual string A() => "E1"; public static string S() => "E1"; }
        public class E2 : E1, IA1<string> { public new virtual string A() => "E2"; public new static string S() => "E2"; }
        public class E3 : E1, IA1<string> { string IA1<string>.A() => "E3"; static string IA1<string>.S() => "E3"; }
        public class E4 : E1, IA1<string> { }
        public class E5 : IA1<Uri>, IA1<string> { public string A() => "E5"; string IA1<string>.A() => "E5s"; public static string S() => "E5"; static string IA1<string>.S() => "E5s"; }
        public class E6 : IA1<string>, IA1<Uri> { public string A() => "E6"; string IA1<string>.A() => "E6s"; public static string S() => "E6"; static string IA1<string>.S() => "E6s"; }
        public class E7 : IA1<string>, IA1<Uri> { string IA1<Uri>.A() => "E7u"; string IA1<string>.A() => "E7s"; static string IA1<Uri>.S() => "E7u"; static string IA1<string>.S() => "E7s"; }
        public class E8 : E7, IA1<Uri>, IA1<string> { string IA1<Uri>.A() => "E8u"; string IA1<string>.A() => "E8s"; static string IA1<Uri>.S() => "E8u"; static string IA1<string>.S() => "E8s"; }
        public class E9 : IA1<Uri> { string IA1<Uri>.A() => "E9u"; static string IA1<Uri>.S() => "E9u"; }
        public class E10 : E9, IA1<string>, IA1<Uri> { string IA1<Uri>.A() => "E10u"; string IA1<string>.A() => "E10s"; static string IA1<Uri>.S() => "E10u"; static string IA1<string>.S() => "E10s"; }
        public class E11 : E9, IA1<string> { string IA1<string>.A() => "E11s"; static string IA1<string>.S() => "E11s"; }
        public class E12<T> : E1, IA1<T> { string IA1<T>.A() => "E12"; static string IA1<T>.S() => "E12"; }
        public struct T1 : IW { }
        public struct T2 : IV<string> { public string A() => "T2"; }
        public struct T3 : IV<Uri>, IV<string> { string IV<string>.A() => "T3s"; string IV<Uri>.A() => "T3u"; }
        public struct T4 : IGW<string> { }
        public struct T5 : IV<string>, IV<object> { public string A() => "T5"; string IV<object>.M() => "T5m"; static string IV<object>.S() => "T5S"; }
        public struct T6 : IIn<object> { }
        public interface IP { string M(); string Q(); }
        public class R1 : IP { string IP.M() => "1"; public virtual string M() => "R1M"; public virtual string Q() => "R1Q"; }
        public class R2 : R1, IP { }
        public class R3 : R1, IP { public override string M() => "R3M"; public new virtual string Q() => "R3Q"; }
        public class R4 : R3 { public override string Q() => "R4Q"; }
        public class R0 { public virtual string M() => "R0M"; public string Q() => "R0Q"; }
        public class R5 : R0, IP { }
        public class R6 : R5, IP { public override string M() => "R6M"; }
        public class R7<T> : IV<T> { string IV<T>.A() => "R7"; public virtual string A() => "R7A"; }
        public class R8 : R7<string>, IV<string> { }
        public interface IIn<in T> { string M() => "in" + N.Of<T>(); static virtual string S() => "in" + N.Of<T>(); }
        public interface IInX : IIn<object> { string IIn<object>.M() => "InX"; static string IIn<object>.S() => "InX"; }
        public class D1 : IIn<object> { }
        public class D2 : IInX { }

        public static class EntryPoint
        {
            static string I<T>(object o) { var v = (IV<T>)o; Func<string> f = v.M; return v.M() + "," + v.A() + "," + f(); }
            static string S<C, T>() where C : IV<T> { Func<string> f = C.S; return C.S() + "," + f(); }
            static string J<T>(object o) => ((IIn<T>)o).M();
            static string K<C, T>() where C : IIn<T> => C.S();
            static string W(string n, string v) => n + ": " + v;
            static string F<C, T>(string n) where C : IV<T>, new() { var c = new C(); return W(n, c.M() + "," + c.A() + " " + C.S() + " " + ((IV<T>)c).M() + "," + ((IV<T>)c).A()); }
            static string G<C, T>() where C : IIn<T>, new() { var c = new C(); return c.M() + " " + C.S() + " " + ((IIn<T>)c).M(); }
            static string E<C, T>(string n) where C : IA1<T>, new() { var v = (IA1<T>)new C(); Func<string> f = v.A, g = C.S; return W(n, v.A() + "," + f() + " " + C.S() + "," + g()); }
            static string R(IP p) => p.M() + "," + p.Q();

            private static string Answer(int input) => input switch
            {
                0 => W("r1", R(new R1())),
                1 => W("r2", R(new R2())),
                2 => W("r3", R(new R3())),
                3 => W("r4", R(new R4())),
                4 => W("r5", R(new R5())),
                5 => W("r6", R(new R6())),
                6 => W("r8", I<object>(new R8()) + " " + I<string>(new R8())),
                7 => F<T1, object>("t1"),
                8 => F<T1, string>("t1s"),
                9 => F<T2, object>("t2"),
                10 => F<T2, string>("t2s"),
                11 => F<T3, object>("t3"),
                12 => F<T3, string>("t3s"),
                13 => F<T4, object>("t4"),
                14 => F<T4, string>("t4s"),
                15 => F<T5, object>("t5"),
                16 => W("t6", G<T6, string>() + " " + G<T6, object>()),
                17 => E<E1, object>("e1"),
                18 => E<E2, object>("e2"),
                19 => E<E2, string>("e2s"),
                20 => E<E3, object>("e3"),
                21 => E<E3, string>("e3s"),
                22 => E<E4, object>("e4"),
                23 => E<E4, string>("e4s"),
                24 => E<E5, object>("e5"),
                25 => E<E5, string>("e5s"),
                26 => E<E6, object>("e6"),
                27 => E<E6, string>("e6s"),
                28 => E<E7, object>("e7"),
                29 => E<E7, string>("e7s"),
                30 => E<E8, object>("e8"),
                31 => E<E8, string>("e8s"),
                32 => E<E9, object>("e9"),
                33 => E<E10, object>("e10"),
                34 => E<E10, string>("e10s"),
                35 => E<E11, object>("e11"),
                36 => E<E11, string>("e11s"),
                37 => E<E12<string>, object>("e12"),
                38 => E<E12<string>, string>("e12s"),
                39 => W("i1", I<object>(new C1()) + " " + I<string>(new C1())),
                40 => W("i2", I<object>(new C2())),
                41 => W("i3", I<object>(new C3()) + " " + I<string>(new C3())),
                42 => W("i4", I<object>(new C4())),
                43 => W("i5", I<object>(new C5())),
                44 => W("i6", I<object>(new C6()) + " " + I<string>(new C6())),
                45 => W("i7", I<object>(new C7()) + " " + I<string>(new C7())),
                46 => W("i8", I<object>(new C8())),
                47 => W("i9", I<object>(new C9()) + " " + I<string>(new C9())),
                48 => W("i10", I<object>(new C10()) + " " + I<Exception>(new C10())),
                49 => W("i11", I<object>(new C11())),
                50 => W("i12", I<object>(new C12()) + " " + I<string>(new C12())),
                51 => W("s11", S<C11, object>()),
                52 => W("s12", S<C12, object>() + " " + S<C12, string>()),
                53 => W("s1", S<C1, object>() + " " + S<C1, string>()),
                54 => W("s2", S<C2, object>()),
                55 => W("s3", S<C3, object>() + " " + S<C3, string>()),
                56 => W("s6", S<C6, object>() + " " + S<C6, string>()),
                57 => W("s7", S<C7, object>() + " " + S<C7, string>()),
                58 => W("s9", S<C9, object>() + " " + S<C9, string>()),
                59 => W("s10e", S<C10, Exception>()),
                60 => W("j1", J<string>(new D1()) + " " + J<object>(new D1())),
                61 => W("j2", J<string>(new D2())),
                62 => W("k1", K<D1, string>()),
                63 => W("k2", K<D2, string>()),
                64 => W("s4", S<C4, object>()),
                65 => W("s5", S<C5, object>()),
                66 => W("s8", S<C8, object>()),
                _ => W("s10o", S<C10, object>()),
            };

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var letter in Answer(input)) hash = unchecked(hash * 31 + letter);
                return hash;
            }
        }
        """;
}
