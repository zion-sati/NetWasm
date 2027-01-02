// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Reference fields that explicit layout gives one address hold the same object: a call through one runs the method of an object
// stored through the other, and a type test answers for the object that is there.
public sealed class OverlappingReferenceCorpusTests(CorrectnessTestRunner runner)
{
    private const string Calls = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq.Expressions;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.OverlappingReferenceCalls;

        // The object is stored through one field and called through the other.
        public static class DefaultMethod
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.Sides();
        }

        public static class DefaultMethodInStructs
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.N.Held.Sides();
        }

        public static class OverriddenDefaultMethod
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public interface IFiner : ISpecial { int ISpecial.Sides() => 7100 + (GetHashCode() & 0); }
            public sealed class K1 : IFiner { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : IFiner { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : IFiner { public int A = 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.Sides();
        }

        public static class OwnMethod
        {
            public interface ISpecial { int Sides(); }
            public sealed class K1 : ISpecial { private readonly int[] _n = [7001]; public int Sides() => _n[0]; }
            public sealed class K2 { public int M = 64; public int P = 5; }
            public sealed class K3 : ISpecial { private readonly int[] _n = [7003]; public int Sides() => _n[0]; }
            public sealed class K4 { public int M = 64; public int P = 7; }
            public sealed class K5 : ISpecial { private readonly int[] _n = [7005]; public int Sides() => _n[0]; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.Sides();
        }

        public static class OwnMethodInStructs
        {
            public interface ISpecial { int Sides(); }
            public sealed class K1 : ISpecial { private readonly int[] _n = [7001]; public int Sides() => _n[0]; }
            public sealed class K2 { public int M = 64; public int P = 5; }
            public sealed class K3 : ISpecial { private readonly int[] _n = [7003]; public int Sides() => _n[0]; }
            public sealed class K4 { public int M = 64; public int P = 7; }
            public sealed class K5 : ISpecial { private readonly int[] _n = [7005]; public int Sides() => _n[0]; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.N.Held.Sides();
        }

        public static class DelegateOfTheMethod
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                Func<int> sides = s_both.Held.Sides;
                return sides();
            }
        }

        public static class CallOfATypeParameter
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Call<T>(T value) where T : ISpecial => value.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => Call(s_both.Held);
        }

        public static class StoredByAnExpressionTree
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial;
            public sealed class K2 { public int M = 2; }
            public sealed class K3 : ISpecial;

            [StructLayout(LayoutKind.Explicit)]
            public sealed class Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static readonly Both s_both = new();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                Expression<Func<Both, object>> any = both => both.Any;
                var value = Expression.Parameter(typeof(object));
                Expression.Lambda<Action<Both, object>>(Expression.Assign(any.Body, value), any.Parameters[0], value).Compile()(
                    s_both, kind == 1 ? new K1() : (kind & 1) == 0 ? new K2() : new K3());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.Sides();
        }

        public static class ManyClasses
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial;
            public sealed class K2 { public int M = 2; }
            public sealed class K3 : ISpecial;
            public sealed class K4 { public int M = 4; }
            public sealed class K5 : ISpecial;
            public sealed class M0 : ISpecial;
            public sealed class M1 : ISpecial;
            public sealed class M2 : ISpecial;
            public sealed class M3 : ISpecial;
            public sealed class M4 : ISpecial;
            public sealed class M5 : ISpecial;
            public sealed class M6 : ISpecial;
            public sealed class M7 : ISpecial;
            public sealed class M8 : ISpecial;
            public sealed class M9 : ISpecial;
            public sealed class M10 : ISpecial;
            public sealed class M11 : ISpecial;
            public sealed class M12 : ISpecial;
            public sealed class M13 : ISpecial;
            public sealed class M14 : ISpecial;
            public sealed class M15 : ISpecial;
            public sealed class M16 : ISpecial;
            public sealed class M17 : ISpecial;
            public sealed class M18 : ISpecial;
            public sealed class M19 : ISpecial;
            public sealed class M20 : ISpecial;
            public sealed class M21 : ISpecial;
            public sealed class M22 : ISpecial;
            public sealed class M23 : ISpecial;
            public sealed class M24 : ISpecial;
            public sealed class M25 : ISpecial;
            public sealed class M26 : ISpecial;
            public sealed class M27 : ISpecial;
            public sealed class M28 : ISpecial;
            public sealed class M29 : ISpecial;
            public sealed class M30 : ISpecial;
            public sealed class M31 : ISpecial;
            public sealed class M32 : ISpecial;
            public sealed class M33 : ISpecial;
            public sealed class M34 : ISpecial;
            public sealed class M35 : ISpecial;
            public sealed class M36 : ISpecial;
            public sealed class M37 : ISpecial;
            public sealed class M38 : ISpecial;
            public sealed class M39 : ISpecial;
            public sealed class M40 : ISpecial;
            public sealed class M41 : ISpecial;
            public sealed class M42 : ISpecial;
            public sealed class M43 : ISpecial;
            public sealed class M44 : ISpecial;
            public sealed class M45 : ISpecial;
            public sealed class M46 : ISpecial;
            public sealed class M47 : ISpecial;
            public sealed class M48 : ISpecial;
            public sealed class M49 : ISpecial;
            public sealed class M50 : ISpecial;
            public sealed class M51 : ISpecial;
            public sealed class M52 : ISpecial;
            public sealed class M53 : ISpecial;
            public sealed class M54 : ISpecial;
            public sealed class M55 : ISpecial;
            public sealed class M56 : ISpecial;
            public sealed class M57 : ISpecial;
            public sealed class M58 : ISpecial;
            public sealed class M59 : ISpecial;
            public sealed class M60 : ISpecial;
            public sealed class M61 : ISpecial;
            public sealed class M62 : ISpecial;
            public sealed class M63 : ISpecial;
            public sealed class M64 : ISpecial;
            public sealed class M65 : ISpecial;
            public sealed class M66 : ISpecial;
            public sealed class M67 : ISpecial;
            public sealed class M68 : ISpecial;
            public sealed class M69 : ISpecial;

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                SetAll();
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            // More classes than the analysis lists for one location.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Make(int index) => index switch
            {
                0 => new M0(),
                1 => new M1(),
                2 => new M2(),
                3 => new M3(),
                4 => new M4(),
                5 => new M5(),
                6 => new M6(),
                7 => new M7(),
                8 => new M8(),
                9 => new M9(),
                10 => new M10(),
                11 => new M11(),
                12 => new M12(),
                13 => new M13(),
                14 => new M14(),
                15 => new M15(),
                16 => new M16(),
                17 => new M17(),
                18 => new M18(),
                19 => new M19(),
                20 => new M20(),
                21 => new M21(),
                22 => new M22(),
                23 => new M23(),
                24 => new M24(),
                25 => new M25(),
                26 => new M26(),
                27 => new M27(),
                28 => new M28(),
                29 => new M29(),
                30 => new M30(),
                31 => new M31(),
                32 => new M32(),
                33 => new M33(),
                34 => new M34(),
                35 => new M35(),
                36 => new M36(),
                37 => new M37(),
                38 => new M38(),
                39 => new M39(),
                40 => new M40(),
                41 => new M41(),
                42 => new M42(),
                43 => new M43(),
                44 => new M44(),
                45 => new M45(),
                46 => new M46(),
                47 => new M47(),
                48 => new M48(),
                49 => new M49(),
                50 => new M50(),
                51 => new M51(),
                52 => new M52(),
                53 => new M53(),
                54 => new M54(),
                55 => new M55(),
                56 => new M56(),
                57 => new M57(),
                58 => new M58(),
                59 => new M59(),
                60 => new M60(),
                61 => new M61(),
                62 => new M62(),
                63 => new M63(),
                64 => new M64(),
                65 => new M65(),
                66 => new M66(),
                67 => new M67(),
                68 => new M68(),
                _ => new M69(),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetAll()
            {
                for (var index = 0; index < 70; index++) s_both.W.Any = Make(index);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.N.Held.Sides();
        }

        public static class OverlappingSpans
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            public struct Both { public object Any; }

            [StructLayout(LayoutKind.Explicit)]
            public ref struct Refs
            {
                [FieldOffset(0)] public Span<object> Any;
                [FieldOffset(0)] public Span<ISpecial> Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Any = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                Refs refs = default;
                refs.Any = new Span<object>(ref s_both.Any);
                return refs.Held[0].Sides();
            }
        }

        public static class OverlappingRefs
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            public struct Both { public object Any; }

            [StructLayout(LayoutKind.Explicit)]
            public ref struct Refs
            {
                [FieldOffset(0)] public ref object Any;
                [FieldOffset(0)] public ref ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Any = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                Refs refs = default;
                refs.Any = ref s_both.Any;
                return refs.Held.Sides();
            }
        }

        public static class OverlappingRefsToStructs
        {
            public interface ISpecial { int Sides() => 7000 + (GetHashCode() & 0); }
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            public struct Both { public object Any; }

            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public ref struct Refs
            {
                [FieldOffset(0)] public ref Both Any;
                [FieldOffset(0)] public ref Special Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Any = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                Refs refs = default;
                refs.Any = ref s_both;
                return refs.Held.Held.Sides();
            }
        }

        public static class EntryPoint
        {
            // Every form stores its objects first, so that each is there to be found, then calls those that have the method.
            public static int Run(int form)
            {
                for (var kind = 1; kind <= 5; kind++) Set(form, kind);
                return (Of(form, 1) * 31 + Of(form, 3)) * 31 + Of(form, 5);
            }

            private static int Of(int form, int kind)
            {
                Set(form, kind);
                return Read(form);
            }

            private static void Set(int form, int kind)
            {
                switch (form)
                {
                    case 0: DefaultMethod.Set(kind); break;
                    case 1: DefaultMethodInStructs.Set(kind); break;
                    case 2: OverriddenDefaultMethod.Set(kind); break;
                    case 3: OwnMethod.Set(kind); break;
                    case 4: OwnMethodInStructs.Set(kind); break;
                    case 5: DelegateOfTheMethod.Set(kind); break;
                    case 6: CallOfATypeParameter.Set(kind); break;
                    case 7: StoredByAnExpressionTree.Set(kind); break;
                    case 8: ManyClasses.Set(kind); break;
                    case 9: OverlappingSpans.Set(kind); break;
                    case 10: OverlappingRefs.Set(kind); break;
                    default: OverlappingRefsToStructs.Set(kind); break;
                }
            }

            private static int Read(int form)
            {
                switch (form)
                {
                    case 0: return DefaultMethod.Read();
                    case 1: return DefaultMethodInStructs.Read();
                    case 2: return OverriddenDefaultMethod.Read();
                    case 3: return OwnMethod.Read();
                    case 4: return OwnMethodInStructs.Read();
                    case 5: return DelegateOfTheMethod.Read();
                    case 6: return CallOfATypeParameter.Read();
                    case 7: return StoredByAnExpressionTree.Read();
                    case 8: return ManyClasses.Read();
                    case 9: return OverlappingSpans.Read();
                    case 10: return OverlappingRefs.Read();
                    default: return OverlappingRefsToStructs.Read();
                }
            }

            public static int Trace() => 0;
        }
        """;

    private const string TypeTests = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq.Expressions;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.OverlappingReferenceTypeTests;

        public static class TestedForAnotherInterface
        {
            public interface ISpecial { int Sides(); }
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public int Sides() => 1; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; }
            public sealed class K3 : ISpecial { public int Sides() => 3; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; }
            public sealed class K5 : ISpecial { public int Sides() => 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held is IOther other ? other.Value() : 1;
        }

        public static class TestedForAnotherInterfaceInStructs
        {
            public interface ISpecial { int Sides(); }
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public int Sides() => 1; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; }
            public sealed class K3 : ISpecial { public int Sides() => 3; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; }
            public sealed class K5 : ISpecial { public int Sides() => 5; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.N.Held is IOther other ? other.Value() : 1;
        }

        public static class CastBack
        {
            public interface ISpecial { int Sides(); }
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public int Sides() => 1; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; }
            public sealed class K3 : ISpecial { public int Sides() => 3; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; }
            public sealed class K5 : ISpecial { public int Sides() => 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held is not null && (object)s_both.Held is K2 ? ((K2)(object)s_both.Held).Value() : 1;
        }

        public static class CastToAClass
        {
            public interface ISpecial;
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                try
                {
                    return ((K1)s_both.Held).A;
                }
                catch (InvalidCastException)
                {
                    return -2;
                }
            }
        }

        public static class CastToAClassInStructs
        {
            public interface ISpecial;
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                try
                {
                    return ((K1)s_both.N.Held).A;
                }
                catch (InvalidCastException)
                {
                    return -2;
                }
            }
        }

        public static class TestedForAClass
        {
            public interface ISpecial;
            public sealed class K1 : ISpecial { public int A = 1; }
            public sealed class K2 { public int M = 78; public int P = 5; }
            public sealed class K3 : ISpecial { public int A = 3; }
            public sealed class K4 { public int M = 80; public int P = 7; }
            public sealed class K5 : ISpecial { public int A = 5; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                object held = s_both.Held;
                return held is K2 ? 77 : held is K5 ? 78 : 1;
            }
        }

        // Only one class has the interface, or is the class: the object need not be of it.
        public static class TypeOfTheOnlyClass
        {
            public interface ISpecial;
            public sealed class K1 : ISpecial { public int[] Numbers = [7000]; }
            public sealed class K2 { public int M = 64; public int P = 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K2(); break;
                    case 4: s_both.Any = new K2(); break;
                    default: s_both.Held = new K1(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var held = s_both.Held;
                return held.GetType() == typeof(K1) ? Unsafe.As<K1>(held).Numbers[0] : 2;
            }
        }

        public static class TypeOfTheOnlyClassFromTheField
        {
            public interface ISpecial;
            public sealed class K1 : ISpecial { public int[] Numbers = [7000]; }
            public sealed class K2 { public int M = 64; public int P = 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K2(); break;
                    case 4: s_both.Any = new K2(); break;
                    default: s_both.Held = new K1(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.GetType() == typeof(K1) ? 7000 : 2;
        }

        public static class TypeOfAnUnextendedClass
        {
            public interface ISpecial;
            public class K1 { public int[] Numbers = [7000]; }
            public sealed class K2 { public int M = 64; public int P = 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public K1 Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K2(); break;
                    case 4: s_both.Any = new K2(); break;
                    default: s_both.Held = new K1(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var held = s_both.Held;
                return held.GetType() == typeof(K1) ? held.Numbers[0] : 2;
            }
        }

        public static class TypeOfAnUnextendedClassFromTheField
        {
            public interface ISpecial;
            public class K1 { public int[] Numbers = [7000]; }
            public sealed class K2 { public int M = 64; public int P = 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public K1 Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K2(); break;
                    case 4: s_both.Any = new K2(); break;
                    default: s_both.Held = new K1(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.GetType() == typeof(K1) ? s_both.Held.Numbers[0] : 2;
        }

        public static class TypeOfAPassedClass
        {
            public interface ISpecial;
            public class K1 { public int[] Numbers = [7000]; }
            public sealed class K2 { public int M = 64; public int P = 77; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask<T>(T held) where T : class => held.GetType() == typeof(K1) ? Unsafe.As<K1>(held).Numbers[0] : 2;

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public K1 Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K2(); break;
                    case 4: s_both.Any = new K2(); break;
                    default: s_both.Held = new K1(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => Ask(s_both.Held);
        }

        public static class UnextendedClassTestedForAnother
        {
            public interface ISpecial;
            public class K1 { public int[] Numbers = [7000]; }
            public sealed class K2 { public int M = 64; public int P = 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public K1 Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new K2(); break;
                    case 4: s_both.Any = new K2(); break;
                    default: s_both.Held = new K1(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                object held = s_both.Held;
                return held is K2 other ? other.P : 1;
            }
        }

        // Both fields are of the interface, which every class has.
        public static class OneTypeInTwoStructs
        {
            public interface ISpecial { int Sides(); }
            public sealed class K1 : ISpecial { private readonly int[] _n = [7001]; public int Sides() => _n[0]; }
            public sealed class K2 : ISpecial { private readonly int _m = 64; private readonly int _p = 2; public int Sides() => _m + _p; }
            public sealed class K3 : ISpecial { private readonly int[] _n = [7003]; public int Sides() => _n[0]; }
            public sealed class K4 : ISpecial { private readonly int _m = 64; private readonly int _p = 4; public int Sides() => _m + _p; }
            public sealed class K5 : ISpecial { private readonly int[] _n = [7005]; public int Sides() => _n[0]; }

            public struct Wide { public ISpecial Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.N.Held.Sides();
        }

        public static class OneTypeTwice
        {
            public interface ISpecial { int Sides(); }
            public sealed class K1 : ISpecial { private readonly int[] _n = [7001]; public int Sides() => _n[0]; }
            public sealed class K2 : ISpecial { private readonly int _m = 64; private readonly int _p = 2; public int Sides() => _m + _p; }
            public sealed class K3 : ISpecial { private readonly int[] _n = [7003]; public int Sides() => _n[0]; }
            public sealed class K4 : ISpecial { private readonly int _m = 64; private readonly int _p = 4; public int Sides() => _m + _p; }
            public sealed class K5 : ISpecial { private readonly int[] _n = [7005]; public int Sides() => _n[0]; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public ISpecial Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.Sides();
        }

        // The object keeps its answers whichever way it goes.
        public static class ThroughAByRefLocal
        {
            public interface ISpecial;
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public override string ToString() => "special1"; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K3 : ISpecial { public override string ToString() => "special3"; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K5 : ISpecial { public override string ToString() => "special5"; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(ISpecial held) => (held is IOther other ? other.Value() : 1) * 10 + ((object)held is K2 ? 1 : (object)held is K5 ? 2 : 3);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var other = default(Both);
                ref var both = ref s_both.N.Held is null ? ref other : ref s_both;
                ref var held = ref both.N.Held;
                return Ask(held);
            }
        }

        public static class ThroughAByRefArgument
        {
            public interface ISpecial;
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public override string ToString() => "special1"; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K3 : ISpecial { public override string ToString() => "special3"; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K5 : ISpecial { public override string ToString() => "special5"; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(ISpecial held) => (held is IOther other ? other.Value() : 1) * 10 + ((object)held is K2 ? 1 : (object)held is K5 ? 2 : 3);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int At(ref ISpecial held) => Ask(held);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int In(ref Special special) => Ask(special.Held);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => At(ref s_both.N.Held) + In(ref s_both.N);
        }

        public static class InACopy
        {
            public interface ISpecial;
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public override string ToString() => "special1"; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K3 : ISpecial { public override string ToString() => "special3"; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K5 : ISpecial { public override string ToString() => "special5"; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(ISpecial held) => (held is IOther other ? other.Value() : 1) * 10 + ((object)held is K2 ? 1 : (object)held is K5 ? 2 : 3);

            private static Special s_special;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Both Copy(Both both) => both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var copy = Copy(s_both);
                s_special = copy.N;
                var special = s_special;
                object boxed = special;
                return Ask(special.Held) + Ask(((Special)boxed).Held);
            }
        }

        public static class InAnInlineArray
        {
            public interface ISpecial;
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public override string ToString() => "special1"; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K3 : ISpecial { public override string ToString() => "special3"; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K5 : ISpecial { public override string ToString() => "special5"; }

            [InlineArray(3)]
            public struct Three { private Special _element; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(ISpecial held) => (held is IOther other ? other.Value() : 1) * 10 + ((object)held is K2 ? 1 : (object)held is K5 ? 2 : 3);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var three = default(Three);
                three[1] = s_both.N;
                return Ask(three[1].Held);
            }
        }

        public static class ThroughALambda
        {
            public interface ISpecial;
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public override string ToString() => "special1"; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K3 : ISpecial { public override string ToString() => "special3"; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; public override string ToString() => "own" + _p; }
            public sealed class K5 : ISpecial { public override string ToString() => "special5"; }

            public struct Wide { public object Any; }
            public struct Special { public ISpecial Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Special N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = new K1(); break;
                    case 2: s_both.W.Any = new K2(); break;
                    case 3: s_both.N.Held = new K3(); break;
                    case 4: s_both.W.Any = new K4(); break;
                    default: s_both.N.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(ISpecial held) => (held is IOther other ? other.Value() : 1) * 10 + ((object)held is K2 ? 1 : (object)held is K5 ? 2 : 3);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Same<T>(T value) => value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var (special, number) = (Same(s_both.N), 3);
                Func<int> ask = () => Ask(special.Held) + number;
                return ask();
            }
        }

        public static class ObjectsTheRuntimeMakes
        {
            public interface ISpecial;
            public sealed class K1 : ISpecial;

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = "a string"; break;
                    case 3: s_both.Any = 12345; break;
                    case 4: s_both.Any = (Func<int>)(static () => 77); break;
                    default: s_both.Any = new int[3]; break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                object held = s_both.Held;
                return held is K1 ? 1 : held is string text ? text.Length : held is int number ? number : held is Func<int> call ? call() : 5;
            }
        }

        // The object goes on as every type the field is assignable to.
        public static class PassedAsAWiderInterface
        {
            public class A;
            public sealed class B : A;
            public interface IOther { int Value(); }
            public sealed class K2 : IOther { public int Value() => 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public IReadOnlyList<A> Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new List<A> { new() }; break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new List<B> { new(), new() }; break;
                    case 4: s_both.Any = new System.Collections.ObjectModel.ReadOnlyCollection<B>(new List<B> { new(), new(), new() }); break;
                    default: s_both.Held = new List<B>(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(IReadOnlyList<object> held) => held is IOther other ? other.Value() : held is List<B> list ? 100 + list.Count : 200 + held.Count;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => Ask(s_both.Held);
        }

        public static class PassedAsASequence
        {
            public class A;
            public sealed class B : A;
            public interface IOther { int Value(); }
            public sealed class K2 : IOther { public int Value() => 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public IReadOnlyList<A> Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new List<A> { new() }; break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new List<B> { new(), new() }; break;
                    case 4: s_both.Any = new System.Collections.ObjectModel.ReadOnlyCollection<B>(new List<B> { new(), new(), new() }); break;
                    default: s_both.Held = new List<B>(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(IEnumerable<object> held)
            {
                if (held is IOther other) return other.Value();
                var count = held is IReadOnlyList<B> ? 100 : 0;
                foreach (var item in held) count += item is B ? 10 : 1;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => Ask(s_both.Held);
        }

        public static class PassedAsAWiderArray
        {
            public class A;
            public sealed class B : A;
            public interface IOther { int Value(); }
            public sealed class K2 : IOther { public int Value() => 77; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public A[] Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new A[2]; break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Any = new B[1]; break;
                    case 4: s_both.Any = new K2(); break;
                    default: s_both.Held = new B[3]; break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Ask(object[] held)
            {
                object given = held;
                return given is IOther other ? other.Value() : given is B[] ? 100 : given is A[] ? 200 : 300;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => Ask(s_both.Held);
        }

        public static class InGenericStructs
        {
            public interface ISpecial { int Sides(); }
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public int Sides() => 1; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; }
            public sealed class K3 : ISpecial { public int Sides() => 3; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; }
            public sealed class K5 : ISpecial { public int Sides() => 5; }

            public struct Wrap<T> { public T Item; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Wrap<object> Any;
                [FieldOffset(0)] public Wrap<ISpecial> Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any.Item = new K1(); break;
                    case 2: s_both.Any.Item = new K2(); break;
                    case 3: s_both.Held.Item = new K3(); break;
                    case 4: s_both.Any.Item = new K4(); break;
                    default: s_both.Held.Item = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held.Item is IOther other ? other.Value() : 1;
        }

        public static class InAnArgumentOfAGenericStruct
        {
            public interface ISpecial { int Sides(); }
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public int Sides() => 1; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; }
            public sealed class K3 : ISpecial { public int Sides() => 3; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; }
            public sealed class K5 : ISpecial { public int Sides() => 5; }

            public struct Wrap<T> { public T Item; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wrap<T> Held<T>(Wrap<T> value) => value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var wrapped = new Wrap<Both> { Item = s_both };
                return Held(wrapped).Item.Held is IOther other ? other.Value() : 1;
            }
        }

        public static class InAClass
        {
            public interface ISpecial { int Sides(); }
            public interface IOther { int Value(); }
            public sealed class K1 : ISpecial, IOther { public int Sides() => 1; public int Value() => 7000; }
            public sealed class K2 : IOther { private readonly int _p = 5; public int Value() => 200 + _p; }
            public sealed class K3 : ISpecial { public int Sides() => 3; }
            public sealed class K4 : IOther { private readonly int _p = 7; public int Value() => 200 + _p; }
            public sealed class K5 : ISpecial { public int Sides() => 5; }

            [StructLayout(LayoutKind.Explicit)]
            public sealed class Both
            {
                [FieldOffset(0)] public object Any;
                [FieldOffset(0)] public ISpecial Held;
            }

            private static readonly Both s_both = new();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.Any = new K1(); break;
                    case 2: s_both.Any = new K2(); break;
                    case 3: s_both.Held = new K3(); break;
                    case 4: s_both.Any = new K4(); break;
                    default: s_both.Held = new K5(); break;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => s_both.Held is IOther other ? other.Value() : 1;
        }

        public static class ManyDelegates
        {
            public struct Wide { public object Any; }
            public struct Call { public Func<int> Held; }

            [StructLayout(LayoutKind.Explicit)]
            public struct Both
            {
                [FieldOffset(0)] public Call N;
                [FieldOffset(0)] public Wide W;
            }

            private static Both s_both;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Set(int kind)
            {
                switch (kind)
                {
                    case 1: s_both.W.Any = (Func<int>)(static () => 101); break;
                    case 2: s_both.W.Any = (Func<int>)(static () => 102); break;
                    case 3: s_both.N.Held = (Func<int>)(static () => 103); break;
                    case 4: s_both.W.Any = (Func<int>)(static () => 104); break;
                    default: s_both.N.Held = (Func<int>)(static () => 105); break;
                }
            }

            // More delegates than the analysis lists for one location.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Func<int> Make(int index) => index switch
            {
                0 => static () => 0,
                1 => static () => 1,
                2 => static () => 2,
                3 => static () => 3,
                4 => static () => 4,
                5 => static () => 5,
                6 => static () => 6,
                7 => static () => 7,
                8 => static () => 8,
                9 => static () => 9,
                10 => static () => 10,
                11 => static () => 11,
                12 => static () => 12,
                13 => static () => 13,
                14 => static () => 14,
                15 => static () => 15,
                16 => static () => 16,
                17 => static () => 17,
                18 => static () => 18,
                19 => static () => 19,
                20 => static () => 20,
                21 => static () => 21,
                22 => static () => 22,
                23 => static () => 23,
                24 => static () => 24,
                25 => static () => 25,
                26 => static () => 26,
                27 => static () => 27,
                28 => static () => 28,
                29 => static () => 29,
                30 => static () => 30,
                31 => static () => 31,
                32 => static () => 32,
                33 => static () => 33,
                34 => static () => 34,
                35 => static () => 35,
                36 => static () => 36,
                37 => static () => 37,
                38 => static () => 38,
                39 => static () => 39,
                40 => static () => 40,
                41 => static () => 41,
                42 => static () => 42,
                43 => static () => 43,
                44 => static () => 44,
                45 => static () => 45,
                46 => static () => 46,
                47 => static () => 47,
                48 => static () => 48,
                49 => static () => 49,
                50 => static () => 50,
                51 => static () => 51,
                52 => static () => 52,
                53 => static () => 53,
                54 => static () => 54,
                55 => static () => 55,
                56 => static () => 56,
                57 => static () => 57,
                58 => static () => 58,
                59 => static () => 59,
                60 => static () => 60,
                61 => static () => 61,
                62 => static () => 62,
                63 => static () => 63,
                64 => static () => 64,
                65 => static () => 65,
                66 => static () => 66,
                67 => static () => 67,
                68 => static () => 68,
                69 => static () => 69,
                _ => static () => 70,
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read()
            {
                var sum = s_both.N.Held();
                for (var index = 0; index < 71; index++)
                {
                    s_both.W.Any = Make(index);
                    sum = sum * 3 + s_both.N.Held();
                }
                return sum;
            }
        }

        // A field also holds what is stored through the one it shares its address with.
        public static class FieldNeverStoredByName
        {
            public sealed class K { public int A = 40; }
            public struct Held { public K Item; }
            public struct Wide { public object Item; }
            public struct Signed { public int Value; public int Next; }
            public struct Unsigned { public uint Value; public float Next; }

            [StructLayout(LayoutKind.Explicit)]
            public struct References
            {
                [FieldOffset(0)] public Held N;
                [FieldOffset(0)] public Wide W;
            }

            [StructLayout(LayoutKind.Explicit)]
            public struct Numbers
            {
                [FieldOffset(0)] public Signed N;
                [FieldOffset(0)] public Unsigned W;
            }

            public sealed class Holder { public References Objects; public Numbers Values; }

            private static readonly Holder s_holder = new();
            private static References s_objects;
            private static Numbers s_values;
            private static int s_kind;

            public static void Set(int kind)
            {
                s_kind = kind;
                Store(s_holder, kind);
            }

            public static int Read() => Read(s_holder, s_kind);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Store(Holder holder, int kind)
            {
                s_objects.W.Item = holder.Objects.W.Item = kind == 2 ? null : new K();
                s_values.W.Value = holder.Values.W.Value = (uint)kind + 7;
                holder.Values.W.Next = 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Holder holder, int kind) =>
                ((s_objects.N.Item is null ? 1 : s_objects.N.Item.A) * 100 + (holder.Objects.N.Item is { } item ? item.A : 1)) * 1000 +
                s_values.N.Value * 100 + holder.Values.N.Value * 10 + (holder.Values.N.Next >> 23);
        }

        public static class FieldStoredOtherwiseByName
        {
            public sealed class K { public int A = 40; }
            public struct Held { public K Item; }
            public struct Wide { public object Item; }
            public struct Signed { public int Value; public int Next; }
            public struct Unsigned { public uint Value; public float Next; }

            [StructLayout(LayoutKind.Explicit)]
            public struct References
            {
                [FieldOffset(0)] public Held N;
                [FieldOffset(0)] public Wide W;
            }

            [StructLayout(LayoutKind.Explicit)]
            public struct Numbers
            {
                [FieldOffset(0)] public Signed N;
                [FieldOffset(0)] public Unsigned W;
            }

            public sealed class Holder { public References Objects; public Numbers Values; }

            private static readonly Holder s_holder = new();
            private static References s_objects;
            private static Numbers s_values;
            private static int s_kind;

            public static void Set(int kind)
            {
                s_kind = kind;
                Store(s_holder, kind);
            }

            public static int Read() => Read(s_holder, s_kind);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Store(Holder holder, int kind)
            {
                s_objects.N.Item = holder.Objects.N.Item = new K();
                s_values.N.Value = holder.Values.N.Value = 5;
                if (kind == 1) return;
                s_objects.W.Item = holder.Objects.W.Item = null;
                s_values.W.Value = holder.Values.W.Value = (uint)kind + 10;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Holder holder, int kind)
            {
                var result = (s_values.N.Value * 100 + holder.Values.N.Value) * 10 + (s_objects.N.Item is null ? 1 : 2);
                try
                {
                    return result * 100 + holder.Objects.N.Item.A;
                }
                catch (NullReferenceException)
                {
                    return result * 100;
                }
            }
        }

        public static class FieldReadInALoop
        {
            public sealed class K { public int A = 40; }
            public struct Held { public K Item; }
            public struct Wide { public object Item; }
            public struct Signed { public int Value; public int Next; }
            public struct Unsigned { public uint Value; public float Next; }

            [StructLayout(LayoutKind.Explicit)]
            public struct References
            {
                [FieldOffset(0)] public Held N;
                [FieldOffset(0)] public Wide W;
            }

            [StructLayout(LayoutKind.Explicit)]
            public struct Numbers
            {
                [FieldOffset(0)] public Signed N;
                [FieldOffset(0)] public Unsigned W;
            }

            public sealed class Holder { public References Objects; public Numbers Values; }

            private static readonly Holder s_holder = new();
            private static Numbers s_values;
            private static int s_kind;

            public static void Set(int kind)
            {
                s_kind = kind;
                Store(s_holder, kind);
            }

            public static int Read() => Read(s_holder, s_kind);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Store(Holder holder, int kind) => holder.Objects.N.Item = new K();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Holder holder, int kind)
            {
                var sum = holder.Values.N.Value = s_values.N.Value = 1;
                for (var index = 0; index < kind + 3; index++)
                {
                    holder.Values.N.Value += 3;
                    holder.Values.W.Value *= 2;
                    sum += holder.Values.N.Value + holder.Objects.N.Item.A;
                    s_values.W.Value += 2;
                    sum += s_values.N.Value;
                    if (index == 1) holder.Objects.W.Item = new K { A = 7 };
                }
                var before = s_values.N.Value;
                s_values.W.Value = 9;
                return (sum * 10 + before) * 10 + s_values.N.Value;
            }
        }

        public static class EntryPoint
        {
            // The form's answers for each of its objects, all stored first, so that each is there to be found.
            public static int Run(int form)
            {
                var answers = 0;
                for (var kind = 1; kind <= 5; kind++) Set(form, kind);
                for (var kind = 1; kind <= 5; kind++)
                {
                    Set(form, kind);
                    answers = answers * 31 + Read(form);
                }
                return answers;
            }

            private static void Set(int form, int kind)
            {
                switch (form)
                {
                    case 0: TestedForAnotherInterface.Set(kind); break;
                    case 1: TestedForAnotherInterfaceInStructs.Set(kind); break;
                    case 2: CastBack.Set(kind); break;
                    case 3: CastToAClass.Set(kind); break;
                    case 4: CastToAClassInStructs.Set(kind); break;
                    case 5: TestedForAClass.Set(kind); break;
                    case 6: TypeOfTheOnlyClass.Set(kind); break;
                    case 7: TypeOfTheOnlyClassFromTheField.Set(kind); break;
                    case 8: TypeOfAnUnextendedClass.Set(kind); break;
                    case 9: TypeOfAnUnextendedClassFromTheField.Set(kind); break;
                    case 10: TypeOfAPassedClass.Set(kind); break;
                    case 11: UnextendedClassTestedForAnother.Set(kind); break;
                    case 12: OneTypeInTwoStructs.Set(kind); break;
                    case 13: OneTypeTwice.Set(kind); break;
                    case 14: ThroughAByRefLocal.Set(kind); break;
                    case 15: ThroughAByRefArgument.Set(kind); break;
                    case 16: InACopy.Set(kind); break;
                    case 17: InAnInlineArray.Set(kind); break;
                    case 18: ThroughALambda.Set(kind); break;
                    case 19: ObjectsTheRuntimeMakes.Set(kind); break;
                    case 20: PassedAsAWiderInterface.Set(kind); break;
                    case 21: PassedAsASequence.Set(kind); break;
                    case 22: PassedAsAWiderArray.Set(kind); break;
                    case 23: InGenericStructs.Set(kind); break;
                    case 24: InAnArgumentOfAGenericStruct.Set(kind); break;
                    case 25: InAClass.Set(kind); break;
                    case 26: ManyDelegates.Set(kind); break;
                    case 27: FieldNeverStoredByName.Set(kind); break;
                    case 28: FieldStoredOtherwiseByName.Set(kind); break;
                    default: FieldReadInALoop.Set(kind); break;
                }
            }

            private static int Read(int form)
            {
                switch (form)
                {
                    case 0: return TestedForAnotherInterface.Read();
                    case 1: return TestedForAnotherInterfaceInStructs.Read();
                    case 2: return CastBack.Read();
                    case 3: return CastToAClass.Read();
                    case 4: return CastToAClassInStructs.Read();
                    case 5: return TestedForAClass.Read();
                    case 6: return TypeOfTheOnlyClass.Read();
                    case 7: return TypeOfTheOnlyClassFromTheField.Read();
                    case 8: return TypeOfAnUnextendedClass.Read();
                    case 9: return TypeOfAnUnextendedClassFromTheField.Read();
                    case 10: return TypeOfAPassedClass.Read();
                    case 11: return UnextendedClassTestedForAnother.Read();
                    case 12: return OneTypeInTwoStructs.Read();
                    case 13: return OneTypeTwice.Read();
                    case 14: return ThroughAByRefLocal.Read();
                    case 15: return ThroughAByRefArgument.Read();
                    case 16: return InACopy.Read();
                    case 17: return InAnInlineArray.Read();
                    case 18: return ThroughALambda.Read();
                    case 19: return ObjectsTheRuntimeMakes.Read();
                    case 20: return PassedAsAWiderInterface.Read();
                    case 21: return PassedAsASequence.Read();
                    case 22: return PassedAsAWiderArray.Read();
                    case 23: return InGenericStructs.Read();
                    case 24: return InAnArgumentOfAGenericStruct.Read();
                    case 25: return InAClass.Read();
                    case 26: return ManyDelegates.Read();
                    case 27: return FieldNeverStoredByName.Read();
                    case 28: return FieldStoredOtherwiseByName.Read();
                    default: return FieldReadInALoop.Read();
                }
            }

            public static int Trace() => 0;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ACallRunsTheMethodOfTheObjectStoredThroughTheOtherField(FinalWasmOptimization optimization) =>
        Run("Calls", Calls, 12, optimization);

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ATypeTestAnswersForTheObjectStoredThroughTheOtherField(FinalWasmOptimization optimization) =>
        Run("TypeTests", TypeTests, 30, optimization);

    private void Run(string name, string source, int forms, FinalWasmOptimization optimization) =>
        runner.Run(new(
            $"OverlappingReference{name}Corpus{optimization}",
            $"NetWasm.Correctness.OverlappingReference{name}",
            source,
            [.. Enumerable.Range(0, forms)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });
}
