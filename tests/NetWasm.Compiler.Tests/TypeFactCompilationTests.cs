// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Type tests and casts of values whose static type, or the object made in the method, may decide them: each answers as
// desktop .NET does, whether it folds or not. Is, Cast and Unboxed take an object and are inlined, so what the caller
// knows of the value reaches them only through the local their parameter becomes; each value comes from a method of its
// static type that is never inlined, unless the case makes the object itself.
public sealed class TypeFactCompilationTests
{
    private static readonly string[] Cases =
    [
        // Null passes no test and every cast.
        "Is<Base>(NullBase())", "Is<Leaf>(NullLeaf())", "Is<Other>(NullBase())", "Cast<Other>(NullBase())", "Cast<Leaf>(NullLeaf())",
        "Is<string>(null)", "Is<List<int>>(NullList())", "Is<IEnumerable<int>>(NullList())",
        // Classes with subclasses.
        "Is<Base>(BaseHoldingDerived())", "Is<Derived>(BaseHoldingDerived())", "Is<Derived>(BaseHoldingBase())",
        "Is<Leaf>(BaseHoldingLeaf())", "Is<Other>(BaseHoldingDerived())", "Is<object>(BaseHoldingDerived())",
        "Cast<Derived>(BaseHoldingDerived())", "Cast<Derived>(BaseHoldingBase())", "Cast<Other>(BaseHoldingBase())",
        "Cast<Base>(BaseHoldingDerived())", "Is<Base>(ObjectHoldingLeaf())", "Is<Other>(ObjectHoldingLeaf())",
        // Sealed classes, and objects made here.
        "Is<Base>(ALeaf())", "Is<IB>(ALeaf())", "Is<IA>(ALeaf())", "Is<Derived>(ALeaf())", "Cast<IA>(ALeaf())",
        "Is<Derived>(new Base())", "Is<IA>(new Base())", "Is<IA>(new Derived())", "Is<Base>(new Derived())", "Is<Other>(new Derived())",
        "Is<IEnumerable<char>>(\"a\")", "Is<IEnumerable<int>>(\"a\")", "Is<string>(\"a\")", "Is<IComparable<string>>(\"a\")",
        // Interfaces: a class derived from the static one may implement the target.
        "Is<IA>(BaseHoldingDerived())", "Is<IA>(BaseHoldingBase())", "Is<IB>(AHoldingAB())", "Is<IB>(AHoldingDerived())",
        "Is<IA>(AHoldingAB())", "Is<Leaf>(AHoldingAB())", "Is<string>(AHoldingAB())", "Is<AB>(AHoldingAB())", "Is<Base>(AHoldingDerived())",
        "Is<Base>(AHoldingAB())", "Is<Value>(AHoldingValue())", "Is<Value>(AHoldingAB())", "Is<Enumeration>(AHoldingAB())",
        "Is<IA>(ExtendedHoldingBoth())", "Is<IExtended>(AHoldingAB())", "Is<IExtended>(AHoldingBoth())", "Is<int[]>(AHoldingAB())",
        // Variance.
        "Is<IEnumerable<object>>(Strings())", "Is<IEnumerable<object>>(StringSequence())", "Is<IEnumerable<string>>(ObjectSequenceHoldingStrings())",
        "Is<IEnumerable<Base>>(LeafList())", "Is<IList<Base>>(LeafList())", "Is<IEnumerable<object>>(IntList())",
        "Is<Func<object>>(StringFunc())", "Is<Func<string>>(ObjectFuncHoldingString())", "Is<Func<string>>(ObjectFuncHoldingObject())",
        "Is<Func<IB>>(AFuncHoldingAB())", "Is<Func<IB>>(AFuncHoldingA())", "Is<Action<Leaf>>(DerivedActionHoldingBase())",
        "Is<Action<Leaf>>(DerivedActionHoldingDerived())", "Is<Func<int>>(LongFunc())", "Is<Func<int>>(StringFunc())",
        "Is<Action>(StringFunc())", "Is<Delegate>(StringFunc())", "Is<IContra<Leaf>>(BaseContra())", "Is<IContra<Base>>(LeafContraHoldingBase())",
        "Is<IContra<Base>>(LeafContraHoldingLeaf())",
        // Generic classes.
        "Is<Box<int>>(ASub())", "Is<Box<string>>(ASub())", "Is<Sub>(BoxHoldingSub())", "Is<Sub>(BoxHoldingBox())", "Is<Box<long>>(BoxHoldingSub())",
        "Is<List<int>>(IntList())", "Is<List<uint>>(IntList())", "Is<List<int>>(SequenceHoldingList())", "Is<List<int>>(SequenceHoldingArray())",
        "Is<int[]>(SequenceHoldingArray())", "Is<int[]>(IntList())", "Is<IReadOnlyList<int>>(IntList())", "Is<Collection>(IntList())",
        "Is<Collection>(ListHoldingCollection())", "SharedIs<string>(Strings())", "SharedIs<int>(Ints())", "SharedIs<object>(Strings())",
        "Nested<string>(Strings())", "Nested<int>(Ints())",
        // Arrays: elements of one size and sign apart, enums, references and ranks.
        "Is<int[]>(Ints())", "Is<uint[]>(Ints())", "Is<int[]>(IntsHoldingUInts())", "Is<uint[]>(IntsHoldingUInts())",
        "Is<long[]>(Ints())", "Is<Enumeration[]>(Ints())", "Is<int[]>(Enumerations())", "Is<uint[]>(Enumerations())",
        "Is<UnsignedEnumeration[]>(Enumerations())", "Is<byte[]>(SBytes())", "Is<bool[]>(SBytes())", "Is<char[]>(UShorts())",
        "Is<nint[]>(Ints())", "Is<nuint[]>(NInts())", "Is<float[]>(Ints())",
        "Is<int[]>(new uint[1])", "Is<uint[]>(new int[1])", "Is<Enumeration[]>(new int[1])", "Is<short[]>(new int[1])", "Is<string[]>(new object[1])",
        "Is<object[]>(new string[1])", "Is<IList<uint>>(new int[1])", "Is<IList<object>>(new string[1])", "Is<IList<object>>(new int[1])",
        "Is<string[]>(ObjectsHoldingStrings())", "Is<string[]>(ObjectsHoldingObjects())", "Is<object[]>(Strings())", "Is<object[]>(Ints())",
        "Is<IB[]>(AsHoldingABs())", "Is<Base[]>(Leaves())", "Is<int[,]>(Ints())", "Is<int[]>(Plane())", "Is<uint[,]>(Plane())",
        "Is<int[]>(ArrayHoldingInts())", "Is<Array>(Ints())", "Is<ICloneable>(Ints())", "Is<IDisposable>(Ints())", "Is<IList<int>>(Ints())",
        "Is<IList<uint>>(Ints())", "Is<IReadOnlyList<Enumeration>>(Ints())", "Is<IEnumerable<object>>(Ints())", "Is<string>(Ints())",
        "Is<List<int>>(Ints())", "Is<int[]>(\"a\")", "Is<int[]>(ArrayListOf())", "Is<Base>(Leaves())", "Is<Array>(BaseHoldingBase())",
        "Is<int[][]>(Jagged())", "Is<uint[][]>(Jagged())", "Is<object[]>(Jagged())",
        // Boxed values.
        "Is<int>(5)", "Is<uint>(5)", "Is<long>(5)", "Is<Enumeration>(Enumeration.One)", "Is<int>(Enumeration.One)", "Is<Enumeration>(1)",
        "Is<IComparable>(5)", "Is<IComparable<int>>(5)", "Is<IComparable<long>>(5)", "Is<ValueType>(5)", "Is<Enum>(Enumeration.One)", "Is<Enum>(5)",
        "Is<IA>(new Value(3))", "Is<IB>(new Value(3))", "Is<Value>(new Value(3))", "Is<Pair<int>>(new Pair<int>())", "Is<Pair<uint>>(new Pair<int>())",
        "Is<string>(5)", "Is<int>(ValueTypeHoldingInt())", "Is<int>(ValueTypeHoldingLong())", "Is<Enumeration>(EnumHoldingOne())",
        "Is<int>(EnumHoldingOne())", "Is<int>(BaseHoldingBase())", "Is<int>(ComparableHoldingInt())", "Is<int>(ComparableHoldingString())",
        "Unboxed<int>(5)", "Unboxed<int>(Enumeration.One)", "Unboxed<long>(5)", "Unboxed<string>(\"a\")", "Unboxed<string>(NullBase())", "Unboxed<Other>(new Base())",
        // Nullable values.
        "Is<int?>(5)", "Is<int>((int?)5)", "Is<int?>((int?)5)", "Is<int>((int?)null)", "Is<int?>((int?)null)", "Is<long?>(5)", "Is<IComparable>((int?)5)",
        "Is<IComparable>((int?)null)", "Is<int?>(BaseHoldingBase())", "Is<int?>(ComparableHoldingInt())", "Is<Enumeration?>(1)",
        "Is<int>(MaybeInt())", "Is<int>(MaybeNoInt())", "Unboxed<int?>(5)", "Unboxed<int?>(null)",
        // Objects that answer for interfaces their class does not implement.
        "Is<IA>(ADynamic())", "Is<IB>(ADynamic())", "Is<IA>(new Dynamic())", "Is<IB>(new Dynamic())", "Cast<IA>(ADynamic())", "Cast<IB>(ADynamic())",
        "Is<IA>(BaseDynamicHoldingDynamic())", "Is<Other>(ADynamic())", "Is<IDynamicInterfaceCastable>(ADynamic())",
        "Is<Dynamic>(AHoldingDynamic())", "Is<IExtendedByDynamic>(new Dynamic())",
        "Is<IExtended>(ExtendedHoldingDynamic())", "Is<IA>(ExtendedHoldingDynamic())",
        // Locals: two stores, a store on one path only, a loop, a copy of a copy, and one passed by reference.
        "TwoStores(false)", "TwoStores(true)", "OnePath(false)", "OnePath(true)", "Loops(3)", "Copies()", "Exposed()", "Coalesced(false)", "Coalesced(true)",
        "Swapped(3)", "NullThenValue(false)", "NullThenValue(true)", "Caught()",
        // GetType.
        "Named<Base>(new Base())", "Named<Base>(new Derived())", "Named<Leaf>(ALeaf())", "Named<Base>(BaseHoldingDerived())", "Named<Derived>(BaseHoldingDerived())",
        "Named<Base>(NullBase())", "Named<Leaf>(NullLeaf())", "Named<string>(\"a\")", "Named<int>(5)", "Named<List<int>>(IntList())", "Named<List<int>>(ListHoldingCollection())",
        "Named<uint[]>(IntsHoldingUInts())", "Named<int[]>(new int[1])", "Named<Func<object>>(StringFunc())",
        // What Enumerable.Where asks of its source.
        "Pick(IntList())", "Pick(Ints())", "Pick(IntsHoldingUInts())", "Pick(SequenceHoldingList())", "Pick(SequenceHoldingArray())", "Pick(Numbers())", "Pick(new List<int> { 1 })",
        "Pick(NullList())",
    ];

    private static readonly string Source = $$"""
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace TypeFacts;

        public interface IA { }
        public interface IB { }
        public interface IExtended : IA { }
        public interface IExtendedByDynamic : IA { }
        public interface IContra<in T> { }
        public class Base { }
        public class Derived : Base, IA { }
        public sealed class Leaf : Base, IB { }
        public class Other { }
        public class AB : IA, IB { }
        public class Both : AB, IExtended { }
        public class Box<T> { }
        public class Sub : Box<int> { }
        public class Collection : List<int> { }
        public class BaseContra : IContra<Base> { }
        public class LeafContra : IContra<Leaf> { }
        public struct Value(int number) : IA { public int Number = number; }
        public struct Pair<T> { public T First; }
        public enum Enumeration { Zero, One }
        public enum UnsignedEnumeration : uint { Zero, One }

        public class BaseDynamic { }

        public sealed class Dynamic : BaseDynamic, IDynamicInterfaceCastable
        {
            public bool IsInterfaceImplemented(RuntimeTypeHandle interfaceType, bool throwIfNotImplemented) =>
                interfaceType.Equals(typeof(IA).TypeHandle);
            public RuntimeTypeHandle GetInterfaceImplementation(RuntimeTypeHandle interfaceType) => default;
        }

        // Answers for an interface and not for the one that interface extends.
        public sealed class DynamicExtended : IDynamicInterfaceCastable
        {
            public bool IsInterfaceImplemented(RuntimeTypeHandle interfaceType, bool throwIfNotImplemented) =>
                interfaceType.Equals(typeof(IExtended).TypeHandle);
            public RuntimeTypeHandle GetInterfaceImplementation(RuntimeTypeHandle interfaceType) => default;
        }

        public static class EntryPoint
        {
            private const MethodImplOptions Never = MethodImplOptions.NoInlining;
            private const MethodImplOptions Always = MethodImplOptions.AggressiveInlining;

            [MethodImpl(Always)] private static int Is<T>(object value) => value is T ? 1 : 0;
            [MethodImpl(Always)] private static object Through<T>(object value) where T : class => (T)value;
            [MethodImpl(Always)] private static T Unbox<T>(object value) => (T)value;

            [MethodImpl(Never)] private static bool IsNone<T>(T value) => value == null;

            [MethodImpl(Never)] private static Base NullBase() => null;
            [MethodImpl(Never)] private static Leaf NullLeaf() => null;
            [MethodImpl(Never)] private static List<int> NullList() => null;
            [MethodImpl(Never)] private static Base BaseHoldingBase() => new Base();
            [MethodImpl(Never)] private static Base BaseHoldingDerived() => new Derived();
            [MethodImpl(Never)] private static Base BaseHoldingLeaf() => new Leaf();
            [MethodImpl(Never)] private static object ObjectHoldingLeaf() => new Leaf();
            [MethodImpl(Never)] private static Leaf ALeaf() => new Leaf();
            [MethodImpl(Never)] private static IA AHoldingAB() => new AB();
            [MethodImpl(Never)] private static IA AHoldingBoth() => new Both();
            [MethodImpl(Never)] private static IA AHoldingDerived() => new Derived();
            [MethodImpl(Never)] private static IA AHoldingValue() => new Value(1);
            [MethodImpl(Never)] private static IExtended ExtendedHoldingBoth() => new Both();
            [MethodImpl(Never)] private static string[] Strings() => new string[1];
            [MethodImpl(Never)] private static IEnumerable<string> StringSequence() => new List<string>();
            [MethodImpl(Never)] private static IEnumerable<object> ObjectSequenceHoldingStrings() => new List<string>();
            [MethodImpl(Never)] private static List<Leaf> LeafList() => new List<Leaf>();
            [MethodImpl(Never)] private static List<int> IntList() => new List<int> { 1 };
            [MethodImpl(Never)] private static List<int> ListHoldingCollection() => new Collection();
            [MethodImpl(Never)] private static ArrayList ArrayListOf() => new ArrayList();
            [MethodImpl(Never)] private static Func<string> StringFunc() => () => "a";
            [MethodImpl(Never)] private static Func<object> ObjectFuncHoldingString() => StringFunc();
            [MethodImpl(Never)] private static Func<object> ObjectFuncHoldingObject() => () => new object();
            [MethodImpl(Never)] private static Func<long> LongFunc() => () => 1L;
            [MethodImpl(Never)] private static Func<IA> AFuncHoldingAB() => new Func<AB>(() => new AB());
            [MethodImpl(Never)] private static Func<IA> AFuncHoldingA() => new Func<IA>(() => new AB());
            [MethodImpl(Never)] private static Action<Derived> DerivedActionHoldingBase() => new Action<Base>(value => { });
            [MethodImpl(Never)] private static Action<Derived> DerivedActionHoldingDerived() => value => { };
            [MethodImpl(Never)] private static BaseContra BaseContra() => new BaseContra();
            [MethodImpl(Never)] private static IContra<Leaf> LeafContraHoldingBase() => new BaseContra();
            [MethodImpl(Never)] private static IContra<Leaf> LeafContraHoldingLeaf() => new LeafContra();
            [MethodImpl(Never)] private static Sub ASub() => new Sub();
            [MethodImpl(Never)] private static Box<int> BoxHoldingSub() => new Sub();
            [MethodImpl(Never)] private static Box<int> BoxHoldingBox() => new Box<int>();
            [MethodImpl(Never)] private static IEnumerable<int> SequenceHoldingList() => new List<int>();
            [MethodImpl(Never)] private static IEnumerable<int> SequenceHoldingArray() => new int[1];
            [MethodImpl(Never)] private static IEnumerable<int> Numbers() { yield return 1; }
            [MethodImpl(Never)] private static int[] Ints() => new int[1];
            [MethodImpl(Never)] private static int[] IntsHoldingUInts() => (int[])(object)new uint[1];
            [MethodImpl(Never)] private static sbyte[] SBytes() => new sbyte[1];
            [MethodImpl(Never)] private static ushort[] UShorts() => new ushort[1];
            [MethodImpl(Never)] private static nint[] NInts() => new nint[1];
            [MethodImpl(Never)] private static Enumeration[] Enumerations() => new Enumeration[1];
            [MethodImpl(Never)] private static object[] ObjectsHoldingStrings() => new string[1];
            [MethodImpl(Never)] private static object[] ObjectsHoldingObjects() => new object[1];
            [MethodImpl(Never)] private static IA[] AsHoldingABs() => new AB[1];
            [MethodImpl(Never)] private static Leaf[] Leaves() => new Leaf[1];
            [MethodImpl(Never)] private static int[,] Plane() => new int[1, 1];
            [MethodImpl(Never)] private static int[][] Jagged() => new int[1][];
            [MethodImpl(Never)] private static Array ArrayHoldingInts() => new int[1];
            [MethodImpl(Never)] private static ValueType ValueTypeHoldingInt() => 5;
            [MethodImpl(Never)] private static ValueType ValueTypeHoldingLong() => 5L;
            [MethodImpl(Never)] private static Enum EnumHoldingOne() => Enumeration.One;
            [MethodImpl(Never)] private static IComparable ComparableHoldingInt() => 5;
            [MethodImpl(Never)] private static IComparable ComparableHoldingString() => "a";
            [MethodImpl(Never)] private static int? MaybeInt() => 5;
            [MethodImpl(Never)] private static int? MaybeNoInt() => null;
            [MethodImpl(Never)] private static Dynamic ADynamic() => new Dynamic();
            [MethodImpl(Never)] private static BaseDynamic BaseDynamicHoldingDynamic() => new Dynamic();
            [MethodImpl(Never)] private static IA AHoldingDynamic() => (IA)(object)new Dynamic();
            [MethodImpl(Never)] private static IExtended ExtendedHoldingDynamic() => (IExtended)(object)new DynamicExtended();

            // A type parameter in the target, and in a shared generic method's own static types.
            [MethodImpl(Never)] private static int SharedIs<T>(T[] values) =>
                Is<T[]>(values) + Is<IList<T>>(values) * 2 + Is<List<T>>(values) * 4 + Is<string[]>(values) * 8 + Is<Box<T>>(new Box<T>()) * 16 +
                Is<Box<string>>(new Box<T>()) * 32;
            [MethodImpl(Never)] private static int Nested<T>(T[] values) => SharedIs(new T[1][]) + Is<Box<List<T>>>(new Box<List<T>>()) * 64;

            private static int TwoStores(bool second)
            {
                object value = ALeaf();
                if (second) value = IntList();
                return Is<Leaf>(value) + Is<List<int>>(value) * 2 + Is<Other>(value) * 4;
            }

            private static int OnePath(bool stores)
            {
                object value;
                if (stores) value = ALeaf(); else value = null;
                return Is<Leaf>(value) + Is<Base>(value) * 2 + Is<Other>(value) * 4;
            }

            private static int Loops(int count)
            {
                object last = null;
                var total = 0;
                for (var index = 0; index < count; index++)
                {
                    total = total * 10 + Is<Base>(last) + Is<Other>(last) * 2;
                    last = index == 1 ? new Other() : new Base();
                }
                return total;
            }

            private static int Copies()
            {
                IEnumerable<int> first = IntList();
                object second = first;
                object third = second;
                return Is<List<int>>(third) + Is<int[]>(third) * 2 + Is<List<int>>(first) * 4;
            }

            [MethodImpl(Never)] private static void Replace(ref object value) => value = new Other();

            private static int Exposed()
            {
                object value = new Base();
                Replace(ref value);
                return Is<Base>(value) + Is<Other>(value) * 2;
            }

            private static int Coalesced(bool none)
            {
                object value = (none ? NullLeaf() : ALeaf()) ?? (object)new Other();
                return Is<Leaf>(value) + Is<Other>(value) * 2 + Is<Base>(value) * 4;
            }

            private static int Swapped(int count)
            {
                object left = new Base(), right = new Other();
                for (var index = 0; index < count; index++) (left, right) = (right, left);
                return Is<Base>(left) + Is<Base>(right) * 2 + Is<Other>(left) * 4;
            }

            private static int NullThenValue(bool stores)
            {
                object value = null;
                if (stores) value = new Leaf();
                return (value is Leaf leaf && leaf != null ? 1 : 0) + (value is Base ? 2 : 0) + (value is null ? 4 : 0) + Is<Other>(value) * 8;
            }

            private static int Caught()
            {
                object value = null;
                try { value = ALeaf(); throw new InvalidOperationException(); }
                catch (Exception exception) { return Is<Leaf>(value) + Is<InvalidOperationException>(exception) * 2 + Is<ArgumentException>(exception) * 4; }
            }

            [MethodImpl(Always)] private static bool HasType<T>(object value) => value.GetType() == typeof(T);

            private static int Results0(Func<int> run)
            {
                try { return run(); }
                catch (InvalidCastException) { return 1001; }
                catch (NullReferenceException) { return 1002; }
            }

            [MethodImpl(Always)] private static int Picked<T>(IEnumerable<T> source)
            {
                if (source is null) return 9;
                if (source is Box<T>) return 1;
                if (source is T[] array) return array.Length == 0 ? 2 : 3;
                if (source is List<T> list) return list.Count == 0 ? 4 : 5;
                return 6;
            }

            public static int[] Results() =>
            [
        {{string.Join(",\n", Cases.Select(Body))}}
            ];

            public static int Print(int input)
            {
                foreach (var result in Results()) Console.WriteLine(result);
                return input;
            }
        }
        """;

    // Each case in a method of its own, so nothing one case makes is another's to know.
    private static string Body(string text) => "        Results0(() => " + (
        text.StartsWith("Cast<", StringComparison.Ordinal) ? "Through<" + text[5..] + " is null ? 2 : 1"
        : text.StartsWith("Unboxed<", StringComparison.Ordinal) ? "IsNone(Unbox<" + text[8..] + ") ? 2 : 1"
        : text.StartsWith("Named<", StringComparison.Ordinal) ? "HasType<" + text[6..] + " ? 1 : 0"
        : text.StartsWith("Pick(", StringComparison.Ordinal) ? "Picked" + text[4..]
        : text) + ")";

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void TypeTestsAnswerAsDesktopDoes(WasmTarget target, FinalWasmOptimization optimization)
    {
        var expected = InProcessDesktopResults.Of(Source, "TypeFacts.Desktop", "TypeFacts.EntryPoint");
        Assert.Equal(Cases.Length, expected.Length);

        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"TypeFacts{target}{optimization}", Source);
        var compilation = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "TypeFacts.EntryPoint", "Print", target) with
        { Optimization = optimization });
        var actual = CompilerTestSupport.ExecuteWithStandardWasiNodeCapturingOutput(
                compilation.ApplicationModule, assets.Directory, 0, target, compilation.StaticDataEnd)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(int.Parse)
            .ToArray();
        Assert.Equal(Cases.Length, actual.Length);

        var differences = Enumerable.Range(0, Cases.Length)
            .Where(index => actual[index] != expected[index])
            .Select(index => $"{Cases[index]}: {actual[index]}, desktop {expected[index]}")
            .ToList();
        Assert.True(differences.Count == 0,
            $"{differences.Count} of {Cases.Length} cases differ from desktop:\n" + string.Join("\n", differences));
    }

    // Picked, as Enumerable.Where, asks its IEnumerable<T> whether it is a Box<T>, a T[] or a List<T>, and is inlined into
    // each caller. A caller's List<int> answers all three, a new object of an exact class answers a test for a class
    // derived from its own, and a plain IEnumerable<int> answers none. None and O0 keep every test.
    [Theory]
    [InlineData(FinalWasmOptimization.None, 3)]
    [InlineData(FinalWasmOptimization.O0, 3)]
    [InlineData(FinalWasmOptimization.O1, 0)]
    [InlineData(FinalWasmOptimization.O3, 0)]
    [InlineData(FinalWasmOptimization.Oz, 0)]
    public void ACallersTypeDecidesTheTestsOfAnInlinedMethod(FinalWasmOptimization optimization, int listTests)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;

            public class Box<T> { }
            public class Base { }
            public class Derived : Base { }

            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static int Picked<T>(IEnumerable<T> source)
                {
                    if (source is Box<T>) return 1;
                    if (source is T[] array) return array.Length;
                    if (source is List<T> list) return list.Count;
                    return 6;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static int IsDerived(object value) => value is Derived ? 1 : 0;

                [MethodImpl(MethodImplOptions.NoInlining)] private static int OfList(List<int> source) => Picked(source);
                [MethodImpl(MethodImplOptions.NoInlining)] private static int OfSequence(IEnumerable<int> source) => Picked(source);
                [MethodImpl(MethodImplOptions.NoInlining)] private static int OfBase() => IsDerived(new Base());

                // Allocated, so no test for it goes for want of an object.
                [MethodImpl(MethodImplOptions.NoInlining)] private static object Boxed() => new Box<int>();

                // Two classes from one method, so no copy of OfSequence can know its source's.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static IEnumerable<int> Sequence(int length) => length > 0 ? new int[length] : new List<int>();

                public static int Run(int input) => OfList(new List<int> { input }) + OfSequence(Sequence(2)) * 10 +
                    OfSequence(Sequence(0)) * 100 + OfBase() * 1000 + IsDerived(input > 0 ? new Derived() : new Base()) * 10000 +
                    IsDerived(Boxed()) * 100000;
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        Assert.Equal(listTests, Tests(result, "OfList") + (listTests == 0 ? 0 : Tests(result, "Picked")));
        Assert.Equal(listTests == 0 ? 3 : 0, Tests(result, "OfSequence"));
        Assert.Equal(0, Tests(result, "OfBase"));
        Assert.Equal(10021, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 1));
    }

    // The isinst instructions the program keeps in the entry point's method of that name.
    private static int Tests(CompilationResult result, string method) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(body => body.Method.DeclaringType.FullName == "EntryPoint" && body.Method.Definition.Name == method)
            .SelectMany(static body => body.Body.Instructions)
            .Count(static instruction => instruction.Operation == CilOperation.IsInstance);
}
