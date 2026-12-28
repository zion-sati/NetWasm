// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// A type with explicit layout can give its fields one address, and so the fields of the structs it embeds: each of them
// reads what was last stored at that address.
public sealed class ExplicitLayoutStructCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.ExplicitLayoutStructs;

        public interface ISpecial { int Sides(); }

        public interface IDrawn { int Draw(); }

        public class C0 : ISpecial, IDrawn
        {
            public long First = 1, Second = 2;
            public int Number = 7000;
            public int Sides() => Number;
            public virtual int Draw() => Number + 1;
            public override int GetHashCode() => Number + 2;
        }

        public sealed class C1 : C0
        {
            public override int Draw() => Number + 3;
        }

        public sealed class Other : ISpecial, IDrawn
        {
            private readonly int _number = 7777;
            public int Sides() => _number;
            public int Draw() => _number + 1;
            public override int GetHashCode() => _number + 2;
        }

        public struct Wide { public object Any; }

        public struct Special { public ISpecial Held; }

        // The structs of one form: a generic struct's fields are its own in each instantiation, so no form stores into
        // another's.
        public struct Wide<TForm> { public object Any; }

        public struct Special<TForm> { public ISpecial Held; }

        public struct InTwoMethods;
        public struct InNeverStored;
        public struct InHash;
        public struct InTest;
        public struct InCopied;
        public struct InWhole;
        public struct InNested;
        public struct InFieldOverStruct;
        public struct InDelegate;
        public struct InMany;

        public struct Drawn { public IDrawn Held; }

        public struct Call { public Func<int> Held; }

        public struct Box<T> { public int Number; public T Item; }

        public struct Outer { public Box<Special<InNested>> Inner; }

        [InlineArray(3)]
        public struct ThreeObjects { private object _item; }

        [InlineArray(3)]
        public struct ThreeSpecials { private ISpecial _item; }

        public sealed class S0 { public int Number = 0; }
        public sealed class S1 { public int Number = 1; }
        public sealed class S2 { public int Number = 2; }
        public sealed class S3 { public int Number = 3; }
        public sealed class S4 { public int Number = 4; }
        public sealed class S5 { public int Number = 5; }
        public sealed class S6 { public int Number = 6; }
        public sealed class S7 { public int Number = 7; }
        public sealed class S8 { public int Number = 8; }
        public sealed class S9 { public int Number = 9; }
        public sealed class S10 { public int Number = 10; }
        public sealed class S11 { public int Number = 11; }
        public sealed class S12 { public int Number = 12; }
        public sealed class S13 { public int Number = 13; }
        public sealed class S14 { public int Number = 14; }
        public sealed class S15 { public int Number = 15; }
        public sealed class S16 { public int Number = 16; }
        public sealed class S17 { public int Number = 17; }
        public sealed class S18 { public int Number = 18; }
        public sealed class S19 { public int Number = 19; }
        public sealed class S20 { public int Number = 20; }
        public sealed class S21 { public int Number = 21; }
        public sealed class S22 { public int Number = 22; }
        public sealed class S23 { public int Number = 23; }
        public sealed class S24 { public int Number = 24; }
        public sealed class S25 { public int Number = 25; }
        public sealed class S26 { public int Number = 26; }
        public sealed class S27 { public int Number = 27; }
        public sealed class S28 { public int Number = 28; }
        public sealed class S29 { public int Number = 29; }
        public sealed class S30 { public int Number = 30; }
        public sealed class S31 { public int Number = 31; }
        public sealed class S32 { public int Number = 32; }
        public sealed class S33 { public int Number = 33; }
        public sealed class S34 { public int Number = 34; }
        public sealed class S35 { public int Number = 35; }
        public sealed class S36 { public int Number = 36; }
        public sealed class S37 { public int Number = 37; }
        public sealed class S38 { public int Number = 38; }
        public sealed class S39 { public int Number = 39; }
        public sealed class S40 { public int Number = 40; }
        public sealed class S41 { public int Number = 41; }
        public sealed class S42 { public int Number = 42; }
        public sealed class S43 { public int Number = 43; }
        public sealed class S44 { public int Number = 44; }
        public sealed class S45 { public int Number = 45; }
        public sealed class S46 { public int Number = 46; }
        public sealed class S47 { public int Number = 47; }
        public sealed class S48 { public int Number = 48; }
        public sealed class S49 { public int Number = 49; }
        public sealed class S50 { public int Number = 50; }
        public sealed class S51 { public int Number = 51; }
        public sealed class S52 { public int Number = 52; }
        public sealed class S53 { public int Number = 53; }
        public sealed class S54 { public int Number = 54; }
        public sealed class S55 { public int Number = 55; }
        public sealed class S56 { public int Number = 56; }
        public sealed class S57 { public int Number = 57; }
        public sealed class S58 { public int Number = 58; }
        public sealed class S59 { public int Number = 59; }
        public sealed class S60 { public int Number = 60; }
        public sealed class S61 { public int Number = 61; }
        public sealed class S62 { public int Number = 62; }
        public sealed class S63 { public int Number = 63; }
        public sealed class S64 { public int Number = 64; }
        public sealed class S65 { public int Number = 65; }

        [StructLayout(LayoutKind.Explicit)]
        public struct OneMethodLayout
        {
            [FieldOffset(0)] public Wide W;
            [FieldOffset(0)] public Special N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct TwoMethodsLayout
        {
            [FieldOffset(0)] public Wide<InTwoMethods> W;
            [FieldOffset(0)] public Drawn N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct NeverStoredLayout
        {
            [FieldOffset(0)] public Wide<InNeverStored> W;
            [FieldOffset(0)] public Special<InNeverStored> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct HashLayout
        {
            [FieldOffset(0)] public Wide<InHash> W;
            [FieldOffset(0)] public Special<InHash> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct TestLayout
        {
            [FieldOffset(0)] public Wide<InTest> W;
            [FieldOffset(0)] public Special<InTest> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct CopiedLayout
        {
            [FieldOffset(0)] public Wide<InCopied> W;
            [FieldOffset(0)] public Special<InCopied> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct WholeLayout
        {
            [FieldOffset(0)] public Wide<InWhole> W;
            [FieldOffset(0)] public Special<InWhole> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct GenericLayout
        {
            [FieldOffset(0)] public Box<object> W;
            [FieldOffset(0)] public Box<ISpecial> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct NestedLayout
        {
            [FieldOffset(8)] public Box<Wide<InNested>> W;
            [FieldOffset(8)] public Outer N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct RepeatedLayout
        {
            [FieldOffset(0)] public ThreeObjects W;
            [FieldOffset(0)] public ThreeSpecials N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct FieldOverStructLayout
        {
            [FieldOffset(0)] public object W;
            [FieldOffset(0)] public Special<InFieldOverStruct> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct FieldsLayout
        {
            [FieldOffset(0)] public object W;
            [FieldOffset(0)] public ISpecial N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public sealed class InstanceLayout
        {
            [FieldOffset(0)] public object W;
            [FieldOffset(0)] public ISpecial N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct DelegateLayout
        {
            [FieldOffset(0)] public Wide<InDelegate> W;
            [FieldOffset(0)] public Call N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct ManyLayout
        {
            [FieldOffset(0)] public Wide<InMany> W;
            [FieldOffset(0)] public Special<InMany> N;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct PassedLayout
        {
            [FieldOffset(0)] public object W;
            [FieldOffset(0)] public C0 N;
        }

        public static class EntryPoint
        {
            private static OneMethodLayout s_oneMethod;
            private static TwoMethodsLayout s_twoMethods;
            private static NeverStoredLayout s_neverStored;
            private static HashLayout s_hash;
            private static TestLayout s_test;
            private static CopiedLayout s_copied;
            private static WholeLayout s_whole;
            private static GenericLayout s_generic;
            private static NestedLayout s_nested;
            private static RepeatedLayout s_repeated;
            private static FieldOverStructLayout s_fieldOverStruct;
            private static FieldsLayout s_fields;
            private static readonly InstanceLayout s_instance = new();
            private static DelegateLayout s_delegate;
            private static ManyLayout s_many;
            private static PassedLayout s_passed;

            // The form's answers for an object of each class, stored one after another.
            public static int Run(int form) => (Of(form, 0) * 31 + Of(form, 1)) * 31 + Of(form, 2);

            private static int Of(int form, int kind)
            {
                switch (form)
                {
                    case 0: SetOneMethod(kind); return ReadOneMethod();
                    case 1: SetTwoMethods(kind); return ReadTwoMethods();
                    case 2: SetNeverStored(kind); return ReadNeverStored();
                    case 3: SetHash(kind); return ReadHash();
                    case 4: SetTest(kind); return ReadTest();
                    case 5: SetCopied(kind); return ReadCopied();
                    case 6: SetWhole(kind); return ReadWhole();
                    case 7: SetGeneric(kind); return ReadGeneric();
                    case 8: SetNested(kind); return ReadNested();
                    case 9: SetRepeated(kind); return ReadRepeated();
                    case 10: SetFieldOverStruct(kind); return ReadFieldOverStruct();
                    case 11: SetFields(kind); return ReadFields();
                    case 12: SetInstance(kind); return ReadInstance();
                    case 13: SetDelegate(kind); return s_delegate.N.Held();
                    case 14: return Many(kind);
                    default: SetPassed(kind); return HashAt(ref s_passed.N);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetOneMethod(int kind)
            {
                if (kind == 0) s_oneMethod.N.Held = new C0();
                else if (kind == 1) s_oneMethod.N.Held = new C1();
                else s_oneMethod.W.Any = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadOneMethod() => s_oneMethod.N.Held.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetTwoMethods(int kind)
            {
                if (kind == 0) s_twoMethods.N.Held = new C0();
                else if (kind == 1) s_twoMethods.N.Held = new C1();
                else s_twoMethods.W.Any = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadTwoMethods() => s_twoMethods.N.Held.Draw();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetNeverStored(int kind)
            {
                if (kind == 0) s_neverStored.W.Any = new C0();
                else if (kind == 1) s_neverStored.W.Any = new C1();
                else s_neverStored.W.Any = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadNeverStored() => s_neverStored.N.Held.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetHash(int kind)
            {
                if (kind == 0) s_hash.N.Held = new C0();
                else if (kind == 1) s_hash.N.Held = new C1();
                else s_hash.W.Any = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadHash() => s_hash.N.Held.GetHashCode();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetTest(int kind)
            {
                if (kind == 0) s_test.N.Held = new C0();
                else if (kind == 1) s_test.N.Held = new C1();
                else s_test.W.Any = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadTest() => s_test.N.Held is C0 c ? c.Number : s_test.N.Held is Other ? 2 : 3;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetCopied(int kind)
            {
                if (kind == 0) s_copied.N.Held = new C0();
                else if (kind == 1) s_copied.N.Held = new C1();
                else s_copied.W.Any = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadCopied() => SidesOf(s_copied.N);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SidesOf(Special<InCopied> special) => special.Held.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetWhole(int kind)
            {
                if (kind == 0) s_whole.N = new Special<InWhole> { Held = new C0() };
                else if (kind == 1) s_whole.N = new Special<InWhole> { Held = new C1() };
                else s_whole.W = new Wide<InWhole> { Any = new Other() };
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadWhole() => s_whole.N.Held.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetGeneric(int kind)
            {
                if (kind == 0) s_generic.N.Item = new C0();
                else if (kind == 1) s_generic.N.Item = new C1();
                else s_generic.W.Item = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadGeneric() => s_generic.N.Item.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetNested(int kind)
            {
                if (kind == 0) s_nested.N.Inner.Item.Held = new C0();
                else if (kind == 1) s_nested.N.Inner.Item.Held = new C1();
                else s_nested.W.Item.Any = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadNested() => s_nested.N.Inner.Item.Held.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetRepeated(int kind)
            {
                if (kind == 0) s_repeated.N[2] = new C0();
                else if (kind == 1) s_repeated.N[2] = new C1();
                else s_repeated.W[2] = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadRepeated() => s_repeated.N[2].Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetFieldOverStruct(int kind)
            {
                if (kind == 0) s_fieldOverStruct.N.Held = new C0();
                else if (kind == 1) s_fieldOverStruct.N.Held = new C1();
                else s_fieldOverStruct.W = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadFieldOverStruct() => s_fieldOverStruct.N.Held.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetFields(int kind)
            {
                if (kind == 0) s_fields.N = new C0();
                else if (kind == 1) s_fields.N = new C1();
                else s_fields.W = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadFields() => s_fields.N.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetInstance(int kind)
            {
                if (kind == 0) s_instance.N = new C0();
                else if (kind == 1) s_instance.N = new C1();
                else s_instance.W = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadInstance() => s_instance.N.Sides();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetDelegate(int kind)
            {
                if (kind == 0) s_delegate.N.Held = static () => 7000;
                else if (kind == 1) s_delegate.N.Held = new C1().Draw;
                else s_delegate.W.Any = (Func<int>)(static () => 7777);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetPassed(int kind)
            {
                if (kind == 0) s_passed.N = new C0();
                else if (kind == 1) s_passed.N = new C1();
                else s_passed.W = new Other();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HashAt(ref C0 held) => held.GetHashCode();

            // More classes than the analysis lists for one location, and one with the interface among them.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Many(int kind)
            {
                var same = 0;
                for (var index = 0; index < 66; index++)
                {
                    s_many.W.Any = Make(index);
                    if (s_many.W.Any is S7 or S65) same++;
                }
                if (kind == 0) s_many.N.Held = new C0();
                else if (kind == 1) s_many.N.Held = new C1();
                else s_many.W.Any = new Other();
                return same + s_many.N.Held.Sides();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Make(int index)
            {
                switch (index)
                {
                    case 0: return new S0();
                    case 1: return new S1();
                    case 2: return new S2();
                    case 3: return new S3();
                    case 4: return new S4();
                    case 5: return new S5();
                    case 6: return new S6();
                    case 7: return new S7();
                    case 8: return new S8();
                    case 9: return new S9();
                    case 10: return new S10();
                    case 11: return new S11();
                    case 12: return new S12();
                    case 13: return new S13();
                    case 14: return new S14();
                    case 15: return new S15();
                    case 16: return new S16();
                    case 17: return new S17();
                    case 18: return new S18();
                    case 19: return new S19();
                    case 20: return new S20();
                    case 21: return new S21();
                    case 22: return new S22();
                    case 23: return new S23();
                    case 24: return new S24();
                    case 25: return new S25();
                    case 26: return new S26();
                    case 27: return new S27();
                    case 28: return new S28();
                    case 29: return new S29();
                    case 30: return new S30();
                    case 31: return new S31();
                    case 32: return new S32();
                    case 33: return new S33();
                    case 34: return new S34();
                    case 35: return new S35();
                    case 36: return new S36();
                    case 37: return new S37();
                    case 38: return new S38();
                    case 39: return new S39();
                    case 40: return new S40();
                    case 41: return new S41();
                    case 42: return new S42();
                    case 43: return new S43();
                    case 44: return new S44();
                    case 45: return new S45();
                    case 46: return new S46();
                    case 47: return new S47();
                    case 48: return new S48();
                    case 49: return new S49();
                    case 50: return new S50();
                    case 51: return new S51();
                    case 52: return new S52();
                    case 53: return new S53();
                    case 54: return new S54();
                    case 55: return new S55();
                    case 56: return new S56();
                    case 57: return new S57();
                    case 58: return new S58();
                    case 59: return new S59();
                    case 60: return new S60();
                    case 61: return new S61();
                    case 62: return new S62();
                    case 63: return new S63();
                    case 64: return new S64();
                    default: return new S65();
                }
            }

            public static int Trace() => 0;
        }
        """;

    // A program of its own: a struct with by-reference fields widens what the analysis takes every field to hold.
    private const string References = """
        #nullable disable
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.ExplicitLayoutReferences;

        public interface ISpecial { int Sides(); }

        public sealed class First : ISpecial
        {
            private readonly long _wide = 1;
            private readonly int _number = 7000;
            public int Sides() => _number + (int)_wide;
        }

        public sealed class Other : ISpecial
        {
            private readonly int _number = 7777;
            public int Sides() => _number;
        }

        [StructLayout(LayoutKind.Explicit)]
        public ref struct AddressLayout
        {
            [FieldOffset(0)] public ref object W;
            [FieldOffset(0)] public ref ISpecial N;
        }

        public static class EntryPoint
        {
            private static object s_any;
            private static ISpecial s_special;

            public static int Run(int input)
            {
                var layout = default(AddressLayout);
                if (input == 1)
                {
                    s_any = new Other();
                    layout.W = ref s_any;
                }
                else
                {
                    s_special = new First();
                    layout.N = ref s_special;
                }
                return SidesAt(layout);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SidesAt(AddressLayout layout) => layout.N.Sides();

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
    public void AFieldReadsWhatWasStoredAtItsAddress(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ExplicitLayoutStructCorpus" + optimization,
            "NetWasm.Correctness.ExplicitLayoutStructs",
            Source,
            [.. Enumerable.Range(0, 16)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AByReferenceFieldRefersToWhatWasAssignedAtItsAddress(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ExplicitLayoutReferenceCorpus" + optimization,
            "NetWasm.Correctness.ExplicitLayoutReferences",
            References,
            [0, 1])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
