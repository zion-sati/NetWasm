// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Correctness;

// Every way a .NET program reads or writes one type's memory as another's, crossed with the shapes on each side
// (RECEIVER_TYPE_FLOW_DESIGN.md, 11.5). The ways: Unsafe.As over an object, Unsafe.As<TFrom, TTo> over an address
// (a struct's, a reference's, an array element's), Unsafe.Read and Write through pointers and bytes, CopyBlock,
// Buffer.MemoryCopy, pointers to fields, offsets (Add, AddByteOffset, Subtract, a span over a field, pointer
// arithmetic) and spans over another type's memory. The shapes: a class with a reference field, a class or struct
// whose field is an integer, a struct with a reference field, struct arrays, integer and byte arrays, reference arrays,
// a box, and values the flow does not follow (array elements an object or an interface bounds). Each case is
// its own program, so a method only the aliased path reaches is reached only there, as in a user's program: input 0
// runs the calls alone, and input 1 stores (or reads) a second type where a call reads the first. Desktop .NET says
// what the calls return: 606 for input 0 and 610 for input 1 in every case inside the documented contract.
public sealed class AliasingMatrixTests(CorrectnessTestRunner runner)
{
    private const string Namespace = "NetWasm.Correctness.Aliasing";

    // The rows whose re-typing Microsoft's documentation leaves undefined: an object read or written as a class it is
    // not (Unsafe.As<T>(object) is "only well-defined if the typical 'safe' casting operation (T)o would have
    // succeeded"; As<TFrom, TTo> leaves "the caller's responsibility to ensure that the cast is legal"), a delegate
    // re-typed to another signature, a reference copied as bytes, an integer or through a pointer (the unsafe code
    // guide: struct-to-class and class-to-struct casts are "an undefined behavior by definition", and a GC reference
    // written without the write barrier is a bug), and an offset from a class's field to a neighbor (the guide: no
    // assumptions about the offsets of anything but primitives and structs with sequential or explicit layout). And the
    // rows that rely on where the runtime puts a field: a struct holding a reference written or read as another struct,
    // as its field, as bytes or through a pointer, and a neighbor reached by an offset from a field of a class or of a
    // struct holding references. StructLayoutAttribute's remarks: for non-blittable types, Sequential "does not control
    // the layout in managed memory"; ECMA-335 I.9.5 lets the runtime lay out an autolayout class "in any way it sees
    // fit". Arrays, [InlineArray] and blittable sequential or explicit structs have a defined layout, and spans over one
    // reference assume none: those rows stay compared. Desktop is no oracle outside the contract: each compiles and
    // validates at every level, and the receiver flow trusts the declared types (RECEIVER_TYPE_FLOW_DESIGN.md, 11.7).
    private static readonly HashSet<string> OutsideTheContract = new(StringComparer.Ordinal)
    {
        "AddressArrayElementAsStructStore", "AddressIntegerAsReferenceRead", "AddressIntegerStructAsStructRead",
        "AddressReferenceAsClassFieldStore", "AddressReferenceAsClassStore", "AddressReferenceAsIntegerCopy",
        "AddressReferenceAsIntegerCopyCastBack", "AddressReferenceAsIntegerCopyThenVirtualCall",
        "AddressReferenceAsStructStore", "AddressStructAsIntegerStructCopy", "AddressStructAsReferenceStore",
        "AddressStructAsStructRead", "AddressStructAsStructStore", "ByteArrayCopyOfOtherClassesCastBack",
        "ByteArrayCopyOfOtherClassesThenVirtualCall", "CopyBlockBetweenStructs",
        "CopyBlockBetweenStructsOfOtherClasses", "CopyBlockOfOtherClassesCastBack",
        "CopyBlockOfOtherClassesThenVirtualCall", "DelegateOfOtherTypeInvoked",
        "IntegerThroughAddressOfCopyOfOtherClasses", "IntegerThroughFixedCopyOfOtherClasses",
        "IntegerThroughPointerCopy", "IntegerThroughPointerCopyOfOtherClasses", "MemoryCopyBetweenFields",
        "ObjectAsOtherClassThenVirtualCall", "ObjectBoxAsClassStore", "ObjectClassAsClassRead",
        "ObjectClassAsClassStore", "ObjectClassAsIntegerClassCopy", "ObjectClassAsIntegerClassFromSlot",
        "ObjectDerivedAsClassStore", "ObjectFromInterfaceStore", "ObjectFromObjectArrayStore",
        "ObjectGenericAsClassStore", "ObjectReferenceArrayAsStructArrayRead", "ObjectStructArrayAsByteArrayCopy",
        "ObjectStructArrayAsIntegerArrayCopy", "ObjectStructArrayAsReferenceArrayStore",
        "ObjectStructArrayAsStructArrayStore", "ObjectStructArrayOfOtherClassesAsByteArrayCopy", "OffsetAdd",
        "OffsetAddByteOffset", "OffsetBackIntoNeighborOfOtherClass", "OffsetBackReadOfNeighborOfOtherClassCastBack",
        "OffsetBytesBackIntoNeighborOfOtherClass", "OffsetBytesReadOfNeighborOfOtherClassCastBack",
        "OffsetIntoDerivedNeighborOfOtherClass", "OffsetIntoLaterDerivedNeighborOfOtherClass",
        "OffsetIntoNeighborOfOtherClass", "OffsetIntoNeighborStructOfOtherType", "OffsetIntoStaticNeighborOfOtherClass",
        "OffsetPointerArithmetic", "OffsetReadOfNeighborOfOtherClass", "OffsetReadOfNeighborOfOtherClassCastBack",
        "OffsetReadOfNeighborOfOtherClassThenVirtualCall", "OffsetSpanOverField", "OffsetSubtract",
        "PointerCopyOfOtherClassesCastBack", "PointerCopyOfOtherClassesThenVirtualCall", "PointerToOtherStruct",
        "ReadUnalignedBytes", "SpanBytesBetweenStructs", "SpanOfOtherStructOverArray",
        "StoreThroughByteArrayViewThenVirtualCall", "StoreThroughIntegerViewCastBack",
        "StoreThroughIntegerViewThenPointerRead", "StoreThroughIntegerViewThenVirtualCall",
        "StoreThroughPointerWriteThenIntegerView", "StoreThroughPointerWriteThenVirtualCall",
        "StoreThroughStackallocViewCastBack", "TopCovariantInterface", "TopInterfaceBoxedStruct",
        "TopInterfaceImplementerMadeLater", "TopInterfaceImplementerThroughBase", "WriteThroughPointer",
        "WriteUnalignedBytes",
    };

    private static IEnumerable<Aliasing> Defined => Cases.Where(static aliasing => !OutsideTheContract.Contains(aliasing.Name));

    public static TheoryData<string, FinalWasmOptimization> Cells
    {
        get
        {
            var cells = new TheoryData<string, FinalWasmOptimization>();
            foreach (var aliasing in Defined)
            {
                foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                    FinalWasmOptimization.Oz, FinalWasmOptimization.O3])
                {
                    cells.Add(aliasing.Name, optimization);
                }
            }
            return cells;
        }
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void AliasedCallsMatchDesktop(string name, FinalWasmOptimization optimization)
    {
        var aliasing = Cases.Single(candidate => candidate.Name == name);
        runner.Run(new("Aliasing" + name, Namespace, Program(aliasing), [0, 1])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });
    }

    public static TheoryData<string> Names
    {
        get
        {
            var names = new TheoryData<string>();
            foreach (var aliasing in Defined) names.Add(aliasing.Name);
            return names;
        }
    }

    public static TheoryData<string, FinalWasmOptimization> UndefinedCells
    {
        get
        {
            var cells = new TheoryData<string, FinalWasmOptimization>();
            foreach (var name in OutsideTheContract.Order(StringComparer.Ordinal))
            {
                foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                    FinalWasmOptimization.Oz, FinalWasmOptimization.O3])
                {
                    cells.Add(name, optimization);
                }
            }
            return cells;
        }
    }

    // A row outside the contract has no answer to compare: it compiles, and the module validates.
    [Theory]
    [MemberData(nameof(UndefinedCells))]
    public void RetypingsOutsideTheContractCompileAndValidate(string name, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("Aliasing" + name,
            Program(Cases.Single(candidate => candidate.Name == name)));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], Namespace + ".EntryPoint", "Run", [], Target: WasmTarget.Wasm32,
            Optimization: optimization));

        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
    }

    // An audit build checks the receivers of every call made direct against the flow's set and fails loudly outside
    // it, so a flow gap shows as a failure rather than another method's result.
    [Theory]
    [MemberData(nameof(Names))]
    public void AuditedAliasedCallsReturnDesktopValues(string name)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("Aliasing" + name,
            Program(Cases.Single(candidate => candidate.Name == name)));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], Namespace + ".EntryPoint", "Run", [], Target: WasmTarget.Wasm32,
            Optimization: FinalWasmOptimization.Oz)
        {
            ReceiverFlowAudit = true,
        });

        Assert.Equal([606, 610], [
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd),
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32, result.StaticDataEnd),
        ]);
    }

    [Fact]
    public void CaseNamesAreDistinct() =>
        Assert.Equal(Cases.Length, Cases.Select(static aliasing => aliasing.Name).Distinct().Count());

    [Fact]
    public void EachRowOutsideTheContractIsACase() =>
        Assert.Subset(Cases.Select(static aliasing => aliasing.Name).ToHashSet(StringComparer.Ordinal), OutsideTheContract);

    private sealed record Aliasing(string Name, string Declarations, string Body);

    private const string Holders = """
        public sealed class HA { public IOp F = new AddOne(); }
        public sealed class HB { public IOp G; }
        public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HA h) => h.F.Apply(5); }
        """;

    private const string Structs = """
        public struct SA { public IOp F; }
        public struct SB { public IOp G; }
        public struct SW { public nint W; }
        public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(SA s) => s.F.Apply(5); }
        """;

    private const string StructArrays = """
        public struct SA { public IOp F; }
        public struct SB { public IOp G; }
        public static class C
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(SA[] a) => a[0].F.Apply(5);
            // 16 elements, so a byte view of the array (its length is the element count) covers a reference's bytes.
            public static SA[] Make()
            {
                var a = new SA[16];
                for (var index = 0; index < a.Length; index++) a[index].F = new AddOne();
                return a;
            }
        }
        """;

    // Slots of unrelated declared types: a reference copied as bits from one to the other is of a type the
    // destination's declared type does not admit.
    private const string OtherClasses = """
        public sealed class HA { public IOp F = new AddOne(); }
        public sealed class HT { public IOp G = new Twice(); }
        public struct SC { public HA H; }
        public struct SD { public HT T; }
        public static class C
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(SC s) => s.H.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int CallFirst(SC[] a) => a[0].H.F.Apply(5);
        }
        """;

    // OtherClasses with virtual calls: what reads the slot calls the object's own override or tests for its type.
    // Not sealed: for a sealed static type desktop's optimizing JIT calls that type's override directly (606) while its
    // first tier calls the object's own (610); for one that is not, every tier calls the object's.
    private const string OtherVirtualClasses = """
        public abstract class HB { public abstract int V(); }
        public class HA : HB { public override int V() => 6; }
        public class HT : HB { public override int V() => 10; }
        public struct SC { public HA H; }
        public struct SD { public HT T; }
        public static class C
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HA h) => h.V();
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(SC s) => s.H.V();
            [MethodImpl(MethodImplOptions.NoInlining)] public static int CallFirst(SC[] a) => a[0].H.V();
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Test(object o) => o is HT t ? t.V() : ((HB)o).V();
        }
        """;

    private const string Neighbors = """
        public sealed class HN { public IOp A = new AddOne(); public IOp B = new AddOne(); }
        public static class C
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static int CallA(HN h) => h.A.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int CallB(HN h) => h.B.Apply(5);
        }
        """;

    private static readonly Aliasing[] Cases =
    [
        // Unsafe.As<T>(object).
        new("ObjectClassAsClassStore", Holders, """
            var h = new HA();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<HB>(h).G = new Twice();
            return before * 100 + C.Call(h);
            """),
        new("ObjectClassAsClassRead", """
            public sealed class HA { public IOp F; }
            public sealed class HB { public IOp G = new AddOne(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HB b) => b.G.Apply(5); }
            """, """
            var b = new HB();
            var h = new HA { F = new Twice() };
            return C.Call(b) * 100 + C.Call(input == 1 ? Unsafe.As<HB>(h) : b);
            """),
        new("ObjectDerivedAsClassStore", """
            public class Base { public IOp F = new AddOne(); }
            public sealed class Derived : Base { }
            public sealed class HB { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(Base b) => b.F.Apply(5); }
            """, """
            Base d = new Derived();
            var before = C.Call(d);
            if (input == 1) Unsafe.As<HB>(d).G = new Twice();
            return before * 100 + C.Call(d);
            """),
        new("ObjectGenericAsClassStore", """
            public sealed class HG<T> { public IOp F = new AddOne(); }
            public sealed class HB { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HG<int> h) => h.F.Apply(5); }
            """, """
            var h = new HG<int>();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<HB>(h).G = new Twice();
            return before * 100 + C.Call(h);
            """),
        new("ObjectClassAsIntegerClassCopy", Holders + """
            public sealed class HT { public IOp G = new Twice(); }
            public sealed class Word { public nint W; }
            """, """
            var h = new HA();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<Word>(h).W = Unsafe.As<Word>(new HT()).W;
            return before * 100 + C.Call(h);
            """),
        new("ObjectClassAsIntegerClassFromSlot", Holders + """
            public sealed class Word { public nint W; }
            """, """
            var h = new HA();
            var before = C.Call(h);
            object twice = new Twice();
            if (input == 1) Unsafe.As<Word>(h).W = Unsafe.As<object, nint>(ref twice);
            return before * 100 + C.Call(h);
            """),
        new("ObjectStructArrayAsStructArrayStore", StructArrays, """
            var a = C.Make();
            var before = C.Call(a);
            if (input == 1) Unsafe.As<SB[]>(a)[0].G = new Twice();
            return before * 100 + C.Call(a);
            """),
        new("ObjectStructArrayAsByteArrayCopy", StructArrays, """
            var a = C.Make();
            var b = new SB[16];
            b[0].G = new Twice();
            var before = C.Call(a);
            if (input == 1) Unsafe.As<byte[]>(b).AsSpan(0, IntPtr.Size).CopyTo(Unsafe.As<byte[]>(a).AsSpan(0, IntPtr.Size));
            return before * 100 + C.Call(a);
            """),
        new("ObjectStructArrayAsIntegerArrayCopy", StructArrays, """
            var a = C.Make();
            var b = new SB[16];
            b[0].G = new Twice();
            var before = C.Call(a);
            if (input == 1) Unsafe.As<nint[]>(a)[0] = Unsafe.As<nint[]>(b)[0];
            return before * 100 + C.Call(a);
            """),
        new("ObjectStructArrayAsReferenceArrayStore", StructArrays, """
            var a = C.Make();
            var before = C.Call(a);
            if (input == 1) MemoryMarshal.GetArrayDataReference(Unsafe.As<IOp[]>(a)) = new Twice();
            return before * 100 + C.Call(a);
            """),
        new("ObjectReferenceArrayAsStructArrayRead", StructArrays, """
            var a = C.Make();
            IOp[] references = [new Twice(), new Twice()];
            return C.Call(a) * 100 + C.Call(input == 1 ? Unsafe.As<SA[]>(references) : a);
            """),
        new("ObjectFromObjectArrayStore", Holders, """
            var h = new HA();
            object[] objects = [h];
            var before = C.Call(h);
            if (input == 1) Unsafe.As<HB>(objects[0]).G = new Twice();
            return before * 100 + C.Call(h);
            """),
        new("ObjectFromInterfaceStore", """
            public interface IMark { }
            public sealed class HA : IMark { public IOp F = new AddOne(); }
            public sealed class HB { public IOp G; }
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HA h) => h.F.Apply(5);
                [MethodImpl(MethodImplOptions.NoInlining)] public static IMark Make() => new HA();
            }
            """, """
            var m = C.Make();
            var before = C.Call((HA)m);
            if (input == 1) Unsafe.As<HB>(m).G = new Twice();
            return before * 100 + C.Call((HA)m);
            """),
        new("ObjectBoxAsClassStore", """
            public struct SA { public IOp F; }
            public sealed class HB { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(object box) => ((SA)box).F.Apply(5); }
            """, """
            object box = new SA { F = new AddOne() };
            var before = C.Call(box);
            if (input == 1) Unsafe.As<HB>(box).G = new Twice();
            return before * 100 + C.Call(box);
            """),

        // Unsafe.As<T>(object) of a value the flow does not follow (an array element an interface bounds): an implementer
        // only through its base class, a covariant instantiation, a boxed struct, an implementer made only after the view.
        new("TopInterfaceImplementerThroughBase", """
            public interface IMark { }
            public class Base : IMark { public IOp F = new AddOne(); }
            public sealed class Derived : Base { }
            public sealed class Other : IMark { public IOp F = new AddOne(); }
            public sealed class View { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(Base h) => h.F.Apply(5); }
            """, """
            IMark[] box = [new Derived(), new Other()];
            var h = (Base)box[0];
            var before = C.Call(h);
            if (input == 1) Unsafe.As<View>(box[0]).G = new Twice();
            return before * 100 + C.Call(h);
            """),
        new("TopCovariantInterface", """
            public interface IRead<out T> { }
            public class Base { }
            public sealed class Derived : Base { }
            public sealed class Box<T> : IRead<T> { public IOp F = new AddOne(); }
            public sealed class View { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(Box<Derived> b) => b.F.Apply(5); }
            """, """
            IRead<Base>[] box = [new Box<Derived>(), new Box<Base>()];
            var b = (Box<Derived>)box[0];
            var before = C.Call(b);
            if (input == 1) Unsafe.As<View>(box[0]).G = new Twice();
            return before * 100 + C.Call(b);
            """),
        new("TopInterfaceBoxedStruct", """
            public interface IMark { }
            public struct S : IMark { public IOp F; }
            public sealed class Other : IMark { public IOp F = new AddOne(); }
            public sealed class View { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(S s) => s.F.Apply(5); }
            """, """
            IMark[] box = [new S { F = new AddOne() }, new Other()];
            var before = C.Call((S)box[0]);
            if (input == 1) Unsafe.As<View>(box[0]).G = new Twice();
            return before * 100 + C.Call((S)box[0]);
            """),
        new("TopInterfaceImplementerMadeLater", """
            public interface IMark { }
            public sealed class Late : IMark { public IOp F = new AddOne(); }
            public sealed class Other : IMark { public IOp F = new AddOne(); }
            public sealed class View { public IOp G; }
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(Late h) => h.F.Apply(5);
                [MethodImpl(MethodImplOptions.NoInlining)] public static IMark Make() => new Late();
            }
            """, """
            IMark[] box = [C.Make(), new Other()];
            var h = (Late)box[0];
            var before = C.Call(h);
            if (input == 1) Unsafe.As<View>(box[0]).G = new Twice();
            return before * 100 + C.Call(h);
            """),

        // Unsafe.As<TFrom, TTo> over an address.
        new("AddressStructAsStructStore", Structs, """
            var s = new SA { F = new AddOne() };
            var before = C.Call(s);
            if (input == 1) Unsafe.As<SA, SB>(ref s).G = new Twice();
            return before * 100 + C.Call(s);
            """),
        new("AddressStructAsStructRead", """
            public struct SA { public IOp F; }
            public struct SB { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(SB b) => b.G.Apply(5); }
            """, """
            var b = new SB { G = new AddOne() };
            var s = new SA { F = new Twice() };
            return C.Call(b) * 100 + C.Call(input == 1 ? Unsafe.As<SA, SB>(ref s) : b);
            """),
        new("AddressStructAsIntegerStructCopy", Structs, """
            var s = new SA { F = new AddOne() };
            var t = new SB { G = new Twice() };
            var before = C.Call(s);
            if (input == 1) Unsafe.As<SA, SW>(ref s).W = Unsafe.As<SB, SW>(ref t).W;
            return before * 100 + C.Call(s);
            """),
        new("AddressStructAsReferenceStore", Structs, """
            var s = new SA { F = new AddOne() };
            var before = C.Call(s);
            if (input == 1) Unsafe.As<SA, IOp>(ref s) = new Twice();
            return before * 100 + C.Call(s);
            """),
        new("AddressReferenceAsStructStore", """
            public struct SB { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(IOp op) => op.Apply(5); }
            """, """
            IOp op = new AddOne();
            var before = C.Call(op);
            if (input == 1) Unsafe.As<IOp, SB>(ref op) = new SB { G = new Twice() };
            return before * 100 + C.Call(op);
            """),
        new("AddressReferenceAsClassStore", Holders + """
            public sealed class HT { public IOp G = new Twice(); }
            """, """
            var h = new HA();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<HA, HT>(ref h) = new HT();
            return before * 100 + C.Call(h);
            """),
        new("AddressReferenceAsClassFieldStore", Holders, """
            var h = new HA();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<HA, HB>(ref h).G = new Twice();
            return before * 100 + C.Call(h);
            """),
        new("AddressReferenceAsIntegerCopy", Holders + """
            public sealed class HT { public IOp G = new Twice(); }
            """, """
            var h = new HA();
            object other = new HT();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<HA, nint>(ref h) = Unsafe.As<object, nint>(ref other);
            return before * 100 + C.Call(h);
            """),
        new("AddressReferenceAsIntegerCopyThenVirtualCall", """
            public abstract class HB { public abstract int V(); }
            // Not sealed: for a sealed static type desktop's optimizing JIT calls that type's override directly (606)
            // while its first tier calls the object's own (610); for one that is not, every tier calls the object's.
            public class HA : HB { public override int V() => 6; }
            public class HT : HB { public override int V() => 10; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HA h) => h.V(); }
            """, """
            var h = new HA();
            object other = new HT();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<HA, nint>(ref h) = Unsafe.As<object, nint>(ref other);
            return before * 100 + C.Call(h);
            """),
        new("ObjectAsOtherClassThenVirtualCall", """
            public abstract class HB { public abstract int V(); }
            // Not sealed: for a sealed static type desktop's optimizing JIT calls that type's override directly (606)
            // while its first tier calls the object's own (610); for one that is not, every tier calls the object's.
            public class HA : HB { public override int V() => 6; }
            public class HT : HB { public override int V() => 10; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HA h) => h.V(); }
            """, """
            object other = input == 1 ? new HT() : new HA();
            return C.Call(new HA()) * 100 + C.Call(Unsafe.As<HA>(other));
            """),
        // A delegate re-typed as another delegate type and invoked: desktop calls the target with the invoke's arguments,
        // which a parameterless instance target ignores.
        new("DelegateOfOtherTypeInvoked", """
            public sealed class Counter { public int Count; public void Bump() => Count++; }
            """, """
            var counter = new Counter();
            Action<object> call = input == 1
                ? Unsafe.As<Action<object>>(new Action(counter.Bump))
                : static state => ((Counter)state).Count += 10;
            call(counter);
            return 600 + counter.Count;
            """),
        new("AddressIntegerAsReferenceRead", """
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(IOp op) => op.Apply(5); }
            """, """
            IOp op = new AddOne();
            IOp twice = new Twice();
            var before = C.Call(op);
            if (input == 1)
            {
                var bits = Unsafe.As<IOp, nint>(ref twice);
                op = Unsafe.As<nint, IOp>(ref bits);
            }
            var result = before * 100 + C.Call(op);
            GC.KeepAlive(twice);
            return result;
            """),
        new("AddressIntegerStructAsStructRead", Structs, """
            IOp twice = new Twice();
            var s = new SA { F = new AddOne() };
            var before = C.Call(s);
            if (input == 1)
            {
                var w = new SW { W = Unsafe.As<IOp, nint>(ref twice) };
                s = Unsafe.As<SW, SA>(ref w);
            }
            var result = before * 100 + C.Call(s);
            GC.KeepAlive(twice);
            return result;
            """),
        new("AddressArrayElementAsStructStore", StructArrays, """
            var a = C.Make();
            var before = C.Call(a);
            if (input == 1) Unsafe.As<SA, SB>(ref a[0]).G = new Twice();
            return before * 100 + C.Call(a);
            """),

        // Unsafe.Read and Write, CopyBlock, Buffer.MemoryCopy and pointers.
        new("WriteThroughPointer", Structs, """
            var s = new SA { F = new AddOne() };
            var before = C.Call(s);
            if (input == 1) Unsafe.Write(Unsafe.AsPointer(ref s), (IOp)new Twice());
            return before * 100 + C.Call(s);
            """),
        new("WriteUnalignedBytes", Structs, """
            var s = new SA { F = new AddOne() };
            var before = C.Call(s);
            if (input == 1) Unsafe.WriteUnaligned(ref Unsafe.As<SA, byte>(ref s), (IOp)new Twice());
            return before * 100 + C.Call(s);
            """),
        new("ReadUnalignedBytes", """
            public struct SA { public IOp F; }
            public struct SB { public IOp G; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(SA s) => s.F.Apply(5); }
            """, """
            var s = new SA { F = new AddOne() };
            var t = new SB { G = new Twice() };
            return C.Call(s) * 100 + C.Call(input == 1 ? Unsafe.ReadUnaligned<SA>(ref Unsafe.As<SB, byte>(ref t)) : s);
            """),
        new("IntegerThroughPointerCopy", Structs, """
            var s = new SA { F = new AddOne() };
            var t = new SB { G = new Twice() };
            var before = C.Call(s);
            if (input == 1) *(nint*)Unsafe.AsPointer(ref s) = *(nint*)Unsafe.AsPointer(ref t);
            return before * 100 + C.Call(s);
            """),
        new("CopyBlockBetweenStructs", Structs, """
            var s = new SA { F = new AddOne() };
            var t = new SB { G = new Twice() };
            var before = C.Call(s);
            if (input == 1) Unsafe.CopyBlock(ref Unsafe.As<SA, byte>(ref s), ref Unsafe.As<SB, byte>(ref t), (uint)IntPtr.Size);
            return before * 100 + C.Call(s);
            """),
        new("MemoryCopyBetweenFields", Holders + """
            public sealed class HT { public IOp G = new Twice(); }
            """, """
            var h = new HA();
            var t = new HT();
            var before = C.Call(h);
            if (input == 1)
            {
                fixed (IOp* destination = &h.F)
                fixed (IOp* source = &t.G)
                {
                    Buffer.MemoryCopy(source, destination, IntPtr.Size, IntPtr.Size);
                }
            }
            return before * 100 + C.Call(h);
            """),
        new("PointerToOtherStruct", Structs, """
            var s = new SA { F = new AddOne() };
            var before = C.Call(s);
            if (input == 1) ((SB*)&s)->G = new Twice();
            return before * 100 + C.Call(s);
            """),

        // A reference copied as bits into a slot whose declared type does not admit it.
        new("CopyBlockBetweenStructsOfOtherClasses", OtherClasses, """
            var s = new SC { H = new HA() };
            var t = new SD { T = new HT() };
            var before = C.Call(s);
            if (input == 1) Unsafe.CopyBlock(ref Unsafe.As<SC, byte>(ref s), ref Unsafe.As<SD, byte>(ref t), (uint)IntPtr.Size);
            return before * 100 + C.Call(s);
            """),
        new("IntegerThroughPointerCopyOfOtherClasses", OtherClasses, """
            var s = new SC { H = new HA() };
            var t = new SD { T = new HT() };
            var before = C.Call(s);
            if (input == 1) *(nint*)Unsafe.AsPointer(ref s) = *(nint*)Unsafe.AsPointer(ref t);
            return before * 100 + C.Call(s);
            """),
        new("ObjectStructArrayOfOtherClassesAsByteArrayCopy", OtherClasses, """
            var a = new SC[16];
            var b = new SD[16];
            a[0].H = new HA();
            b[0].T = new HT();
            var before = C.CallFirst(a);
            if (input == 1) Unsafe.As<byte[]>(b).AsSpan(0, IntPtr.Size).CopyTo(Unsafe.As<byte[]>(a).AsSpan(0, IntPtr.Size));
            return before * 100 + C.CallFirst(a);
            """),
        // The same re-typings with a virtual call on the moved reference, and with a type test that finds it.
        new("AddressReferenceAsIntegerCopyCastBack", OtherVirtualClasses, """
            var h = new HA();
            object other = new HT();
            if (input == 1) Unsafe.As<HA, nint>(ref h) = Unsafe.As<object, nint>(ref other);
            return 600 + C.Test(h);
            """),
        new("CopyBlockOfOtherClassesThenVirtualCall", OtherVirtualClasses, """
            var s = new SC { H = new HA() };
            var t = new SD { T = new HT() };
            var before = C.Call(s);
            if (input == 1) Unsafe.CopyBlock(ref Unsafe.As<SC, byte>(ref s), ref Unsafe.As<SD, byte>(ref t), (uint)IntPtr.Size);
            return before * 100 + C.Call(s);
            """),
        new("CopyBlockOfOtherClassesCastBack", OtherVirtualClasses, """
            var s = new SC { H = new HA() };
            var t = new SD { T = new HT() };
            if (input == 1) Unsafe.CopyBlock(ref Unsafe.As<SC, byte>(ref s), ref Unsafe.As<SD, byte>(ref t), (uint)IntPtr.Size);
            return 600 + C.Test(s.H);
            """),
        new("PointerCopyOfOtherClassesThenVirtualCall", OtherVirtualClasses, """
            var s = new SC { H = new HA() };
            var t = new SD { T = new HT() };
            var before = C.Call(s);
            if (input == 1) *(nint*)Unsafe.AsPointer(ref s) = *(nint*)Unsafe.AsPointer(ref t);
            return before * 100 + C.Call(s);
            """),
        new("PointerCopyOfOtherClassesCastBack", OtherVirtualClasses, """
            var s = new SC { H = new HA() };
            var t = new SD { T = new HT() };
            if (input == 1) *(nint*)Unsafe.AsPointer(ref s) = *(nint*)Unsafe.AsPointer(ref t);
            return 600 + C.Test(s.H);
            """),
        new("ByteArrayCopyOfOtherClassesThenVirtualCall", OtherVirtualClasses, """
            var a = new SC[16];
            var b = new SD[16];
            a[0].H = new HA();
            b[0].T = new HT();
            var before = C.CallFirst(a);
            if (input == 1) Unsafe.As<byte[]>(b).AsSpan(0, IntPtr.Size).CopyTo(Unsafe.As<byte[]>(a).AsSpan(0, IntPtr.Size));
            return before * 100 + C.CallFirst(a);
            """),
        new("ByteArrayCopyOfOtherClassesCastBack", OtherVirtualClasses, """
            var a = new SC[16];
            var b = new SD[16];
            a[0].H = new HA();
            b[0].T = new HT();
            if (input == 1) Unsafe.As<byte[]>(b).AsSpan(0, IntPtr.Size).CopyTo(Unsafe.As<byte[]>(a).AsSpan(0, IntPtr.Size));
            return 600 + C.Test(a[0].H);
            """),
        // Addresses taken with & and fixed, which no Unsafe method sees.
        new("IntegerThroughAddressOfCopyOfOtherClasses", OtherVirtualClasses, """
            var s = new SC { H = new HA() };
            var t = new SD { T = new HT() };
            var before = C.Call(s);
            if (input == 1) *(nint*)&s = *(nint*)&t;
            return before * 100 + C.Call(s);
            """),
        new("IntegerThroughFixedCopyOfOtherClasses", OtherVirtualClasses, """
            var a = new SC[16];
            var b = new SD[16];
            a[0].H = new HA();
            b[0].T = new HT();
            var before = C.CallFirst(a);
            if (input == 1)
            {
                fixed (SC* to = a)
                fixed (SD* from = b)
                {
                    *(nint*)to = *(nint*)from;
                }
            }
            return before * 100 + C.CallFirst(a);
            """),
        // A reference stored into data memory through a view of it as one class, and read back through a view as
        // another: what is read is the stored object, whatever the reading view claims.
        new("StoreThroughIntegerViewThenVirtualCall", OtherVirtualClasses, """
            HB other = input == 1 ? new HT() : new HA();
            var before = C.Call(new HA());
            nint slot = 0;
            Unsafe.As<nint, HB>(ref slot) = other;
            var h = Unsafe.As<nint, HA>(ref slot);
            return before * 100 + C.Call(h);
            """),
        new("StoreThroughIntegerViewCastBack", OtherVirtualClasses, """
            HB other = input == 1 ? new HT() : new HA();
            nint slot = 0;
            Unsafe.As<nint, HB>(ref slot) = other;
            var h = Unsafe.As<nint, HA>(ref slot);
            return 600 + C.Test(h);
            """),
        new("StoreThroughPointerWriteThenVirtualCall", OtherVirtualClasses, """
            HB other = input == 1 ? new HT() : new HA();
            var before = C.Call(new HA());
            nint slot = 0;
            Unsafe.Write(&slot, other);
            var h = Unsafe.Read<HA>(&slot);
            return before * 100 + C.Call(h);
            """),
        new("StoreThroughByteArrayViewThenVirtualCall", OtherVirtualClasses, """
            HB other = input == 1 ? new HT() : new HA();
            var bytes = new byte[16];
            var before = C.Call(new HA());
            Unsafe.As<byte, HB>(ref bytes[0]) = other;
            var h = Unsafe.As<byte, HA>(ref bytes[0]);
            var result = before * 100 + C.Call(h);
            GC.KeepAlive(other);
            return result;
            """),
        new("StoreThroughStackallocViewCastBack", OtherVirtualClasses, """
            HB other = input == 1 ? new HT() : new HA();
            var slot = stackalloc nint[1];
            Unsafe.AsRef<HB>(slot) = other;
            var h = Unsafe.AsRef<HA>(slot);
            return 600 + C.Test(h);
            """),
        // The same memory stored through one form of view and read through another.
        new("StoreThroughPointerWriteThenIntegerView", OtherVirtualClasses, """
            HB other = input == 1 ? new HT() : new HA();
            var before = C.Call(new HA());
            nint slot = 0;
            Unsafe.Write(&slot, other);
            var h = Unsafe.As<nint, HA>(ref slot);
            return before * 100 + C.Call(h);
            """),
        new("StoreThroughIntegerViewThenPointerRead", OtherVirtualClasses, """
            HB other = input == 1 ? new HT() : new HA();
            var before = C.Call(new HA());
            nint slot = 0;
            Unsafe.As<nint, HB>(ref slot) = other;
            var h = Unsafe.Read<HA>(&slot);
            return before * 100 + C.Call(h);
            """),
        new("OffsetReadOfNeighborOfOtherClass", """
            public sealed class HA { public IOp F = new AddOne(); }
            public sealed class HT { public IOp G = new Twice(); }
            public sealed class HM { public HA X = new HA(); public HT Y = new HT(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HA h) => h.F.Apply(5); }
            """, """
            var h = new HM();
            var before = C.Call(h.X);
            var read = input == 1 ? Unsafe.Add(ref h.X, 1) : h.X;
            return before * 100 + C.Call(read);
            """),
        new("OffsetIntoDerivedNeighborOfOtherClass", """
            public sealed class HA { public IOp F = new AddOne(); }
            public sealed class HT { public IOp G = new Twice(); }
            public class HBase { public HT X = new HT(); }
            public sealed class HDerived : HBase { public HA Y = new HA(); }
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HDerived h) => h.Y.F.Apply(5);
                [MethodImpl(MethodImplOptions.NoInlining)] public static void Store(HBase h) => Unsafe.Add(ref h.X, 1) = new HT();
            }
            """, """
            var h = new HDerived();
            var before = C.Call(h);
            if (input == 1) C.Store(h);
            return before * 100 + C.Call(h);
            """),
        new("OffsetIntoLaterDerivedNeighborOfOtherClass", """
            public sealed class HA { public IOp F = new AddOne(); }
            public sealed class HT { public IOp G = new Twice(); }
            public class HBase { public HT X = new HT(); }
            public sealed class HDerived : HBase { public HA Y = new HA(); }
            public interface IMaker { HBase Make(); }
            public sealed class Outer : IMaker { public HBase Make() => ((IMaker)new Inner()).Make(); }
            public sealed class Inner : IMaker { public HBase Make() => new HDerived(); }
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HBase h) => ((HDerived)h).Y.F.Apply(5);
                [MethodImpl(MethodImplOptions.NoInlining)] public static void Store(HBase h) => Unsafe.Add(ref h.X, 1) = new HT();
            }
            """, """
            // The offset's method is called directly, and the derived type is made only behind two interface calls the
            // flow resolves: at O1 and above it is constructed after the offset is seen.
            IMaker maker = new Outer();
            var h = maker.Make();
            var before = C.Call(h);
            if (input == 1) C.Store(h);
            return before * 100 + C.Call(h);
            """),
        new("OffsetReadOfNeighborOfOtherClassThenVirtualCall", """
            public abstract class HB { public abstract int V(); }
            // Not sealed: for a sealed static type desktop's optimizing JIT calls that type's override directly (606)
            // while its first tier calls the object's own (610); for one that is not, every tier calls the object's.
            public class HA : HB { public override int V() => 6; }
            public class HT : HB { public override int V() => 10; }
            public sealed class HM { public HA X = new HA(); public HT Y = new HT(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HA h) => h.V(); }
            """, """
            var h = new HM();
            var before = C.Call(h.X);
            var read = input == 1 ? Unsafe.Add(ref h.X, 1) : h.X;
            return before * 100 + C.Call(read);
            """),
        new("OffsetReadOfNeighborOfOtherClassCastBack", """
            public abstract class HB { public abstract int V(); }
            public class HA : HB { public override int V() => 6; }
            public class HT : HB { public override int V() => 10; }
            public sealed class HM { public HA X = new HA(); public HT Y = new HT(); }
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Call(object o) => o is HT t ? t.V() : ((HB)o).V();
            }
            """, """
            // What is read through the offset address is the neighbor's object, which a type test finds.
            var h = new HM();
            return 600 + C.Call(Unsafe.Add(ref h.X, input));
            """),
        new("OffsetIntoStaticNeighborOfOtherClass", """
            public sealed class HA { public IOp F = new AddOne(); }
            public sealed class HT { public IOp G = new Twice(); }
            public static class S { public static HT X = new HT(); public static HA Y = new HA(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call() => S.Y.F.Apply(5); }
            """, """
            var before = C.Call();
            if (input == 1) Unsafe.Add(ref S.X, 1) = new HT();
            return before * 100 + C.Call();
            """),
        new("OffsetIntoNeighborOfOtherClass", """
            public sealed class HA { public IOp F = new AddOne(); }
            public sealed class HT { public IOp G = new Twice(); }
            public sealed class HM { public HT X = new HT(); public HA Y = new HA(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HM h) => h.Y.F.Apply(5); }
            """, """
            var h = new HM();
            var before = C.Call(h);
            if (input == 1) Unsafe.Add(ref h.X, 1) = new HT();
            return before * 100 + C.Call(h);
            """),

        // Subtract and the byte offsets reach a neighbor as Add does (Subtract and SubtractByteOffset have IL bodies).
        new("OffsetBackIntoNeighborOfOtherClass", """
            public sealed class HA { public IOp F = new AddOne(); }
            public sealed class HT { public IOp G = new Twice(); }
            public sealed class HM { public HA X = new HA(); public HT Y = new HT(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HM h) => h.X.F.Apply(5); }
            """, """
            var h = new HM();
            var before = C.Call(h);
            if (input == 1) Unsafe.Subtract(ref h.Y, 1) = new HT();
            return before * 100 + C.Call(h);
            """),
        new("OffsetBytesBackIntoNeighborOfOtherClass", """
            public sealed class HA { public IOp F = new AddOne(); }
            public sealed class HT { public IOp G = new Twice(); }
            public sealed class HM { public HA X = new HA(); public HT Y = new HT(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HM h) => h.X.F.Apply(5); }
            """, """
            var h = new HM();
            var before = C.Call(h);
            if (input == 1) Unsafe.SubtractByteOffset(ref h.Y, (nint)IntPtr.Size) = new HT();
            return before * 100 + C.Call(h);
            """),
        new("OffsetBackReadOfNeighborOfOtherClassCastBack", """
            public abstract class HB { public abstract int V(); }
            public class HA : HB { public override int V() => 6; }
            public class HT : HB { public override int V() => 10; }
            public sealed class HM { public HT X = new HT(); public HA Y = new HA(); }
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Call(object o) => o is HT t ? t.V() : ((HB)o).V();
            }
            """, """
            var h = new HM();
            return 600 + C.Call(Unsafe.Subtract(ref h.Y, input));
            """),
        new("OffsetBytesReadOfNeighborOfOtherClassCastBack", """
            public abstract class HB { public abstract int V(); }
            public class HA : HB { public override int V() => 6; }
            public class HT : HB { public override int V() => 10; }
            public sealed class HM { public HA X = new HA(); public HT Y = new HT(); }
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Call(object o) => o is HT t ? t.V() : ((HB)o).V();
            }
            """, """
            var h = new HM();
            return 600 + C.Call(Unsafe.AddByteOffset(ref h.X, (nint)(input * IntPtr.Size)));
            """),

        // Offsets to a field's neighbors.
        new("OffsetAdd", Neighbors, """
            var h = new HN();
            var before = C.CallB(h);
            if (input == 1) Unsafe.Add(ref h.A, 1) = new Twice();
            return before * 100 + C.CallB(h);
            """),
        new("OffsetAddByteOffset", Neighbors, """
            var h = new HN();
            var before = C.CallB(h);
            if (input == 1) Unsafe.AddByteOffset(ref h.A, (nint)IntPtr.Size) = new Twice();
            return before * 100 + C.CallB(h);
            """),
        new("OffsetSubtract", Neighbors, """
            var h = new HN();
            var before = C.CallA(h);
            if (input == 1) Unsafe.Subtract(ref h.B, 1) = new Twice();
            return before * 100 + C.CallA(h);
            """),
        new("OffsetSpanOverField", Neighbors, """
            var h = new HN();
            var before = C.CallB(h);
            if (input == 1) MemoryMarshal.CreateSpan(ref h.A, 2)[1] = new Twice();
            return before * 100 + C.CallB(h);
            """),
        new("OffsetPointerArithmetic", Neighbors, """
            var h = new HN();
            var before = C.CallB(h);
            if (input == 1)
            {
                fixed (IOp* first = &h.A)
                {
                    first[1] = new Twice();
                }
            }
            return before * 100 + C.CallB(h);
            """),
        new("OffsetIntoNeighborStructOfOtherType", """
            public struct SA { public IOp F; }
            public struct SB { public IOp G; }
            public sealed class HP { public SA X; public SB Y; }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(HP h) => h.Y.G.Apply(5); }
            """, """
            var h = new HP();
            h.X.F = new AddOne();
            h.Y.G = new AddOne();
            var before = C.Call(h);
            if (input == 1) Unsafe.As<SA, SB>(ref Unsafe.Add(ref h.X, 1)).G = new Twice();
            return before * 100 + C.Call(h);
            """),

        // Spans over a reference variable's own location (no Unsafe): stored through, copied into, and a parameter's.
        new("SpanOverLocalStore", """
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(IOp op) => op.Apply(5); }
            """, """
            IOp op = new AddOne();
            var before = C.Call(op);
            if (input == 1) new Span<IOp>(ref op)[0] = new Twice();
            return before * 100 + C.Call(op);
            """),
        new("SpanOverLocalCopyInto", """
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(IOp op) => op.Apply(5); }
            """, """
            IOp op = new AddOne();
            IOp[] source = [new Twice()];
            var before = C.Call(op);
            if (input == 1) source.AsSpan().CopyTo(new Span<IOp>(ref op));
            return before * 100 + C.Call(op);
            """),
        new("SpanOverParameterStore", """
            public static class C
            {
                [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(IOp op) => op.Apply(5);
                [MethodImpl(MethodImplOptions.NoInlining)] public static void Set(ref IOp op) => MemoryMarshal.CreateSpan(ref op, 1)[0] = new Twice();
            }
            """, """
            IOp op = new AddOne();
            var before = C.Call(op);
            if (input == 1) C.Set(ref op);
            return before * 100 + C.Call(op);
            """),
        new("SpanOverFieldCopyToArray", """
            public sealed class HT { public IOp G = new Twice(); }
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(IOp[] a) => a[0].Apply(5); }
            """, """
            var t = new HT();
            IOp[] a = [new AddOne()];
            var before = C.Call(a);
            if (input == 1) new ReadOnlySpan<IOp>(in t.G).CopyTo(a);
            return before * 100 + C.Call(a);
            """),
        new("ArrayCopyToObjectArray", """
            public static class C { [MethodImpl(MethodImplOptions.NoInlining)] public static int Call(object[] a) => ((IOp)a[0]).Apply(5); }
            """, """
            object[] a = [new AddOne()];
            IOp[] source = [new Twice()];
            var before = C.Call(a);
            if (input == 1) Array.Copy(source, a, 1);
            return before * 100 + C.Call(a);
            """),

        // Spans over another type's memory.
        new("SpanBytesBetweenStructs", Structs, """
            var s = new SA { F = new AddOne() };
            var t = new SB { G = new Twice() };
            var before = C.Call(s);
            if (input == 1)
            {
                MemoryMarshal.CreateSpan(ref Unsafe.As<SB, byte>(ref t), IntPtr.Size)
                    .CopyTo(MemoryMarshal.CreateSpan(ref Unsafe.As<SA, byte>(ref s), IntPtr.Size));
            }
            return before * 100 + C.Call(s);
            """),
        new("SpanOfOtherStructOverArray", StructArrays, """
            var a = C.Make();
            var before = C.Call(a);
            if (input == 1)
                MemoryMarshal.CreateSpan(ref Unsafe.As<SA, SB>(ref MemoryMarshal.GetArrayDataReference(a)), a.Length)[0].G = new Twice();
            return before * 100 + C.Call(a);
            """),
    ];

    private static string Program(Aliasing aliasing) => $$"""
        #nullable disable
        #pragma warning disable CS0649, CS0169, CS8500
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace {{Namespace}};

        public interface IOp { int Apply(int x); }
        public sealed class AddOne : IOp { public int Apply(int x) => x + 1; }
        public sealed class Twice : IOp { public int Apply(int x) => x * 2; }

        {{aliasing.Declarations}}

        public static unsafe class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                {{aliasing.Body}}
            }
        }
        """;
}
