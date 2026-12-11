// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Correctness;

// A call whose receivers the receiver flow found all run one method calls it directly, with only the null check
// (RECEIVER_TYPE_FLOW_DESIGN.md, section 11): nothing tests the receiver's type at run time, so a store the flow does
// not see would run the wrong method. Each case stores a second type where a call reads, by one way a .NET program can,
// and desktop .NET says what the calls return. Through fields: another method, a derived type's constructor, a static
// field, generic instantiations, a struct copy and an array of structs, the field's address (a ref argument,
// Interlocked, Volatile, a ref return, a ref local, an out argument, a generic swap, a span, a pointer,
// LazyInitializer, Unsafe.AsRef of a readonly field, Unsafe.As over a struct), another type's view of the object
// (Unsafe.As), closures, an async method's state across a real suspension, an iterator's parameter copy, a delegate's
// target, an exception, an object initializer, a record's with, a base type's field through a derived reference, a
// clone, an inline array, a thread-static field, a constrained call on a generic field, a virtual setter, a
// dictionary's entries, a delegate to a method that stores, a static readonly field's value, another holder's field,
// a virtual call's result, a catch and a finally, a struct constructor, a cast from object, a nested struct field, a
// generic struct's field, each instantiation's static field, an object Activator makes for new T(), and fields nothing
// stores, or one type or null. Through other receivers: array elements stored through a covariant view,
// Array.Copy, Clone, Fill, Resize, a span, a ref element, Interlocked and the array's data reference; parameters
// through a delegate and a virtual call; call results; casts from object; GCHandle, WeakReference, Task, Lazy and
// TaskCompletionSource round trips; a delegate bound by ldvirtftn; Unsafe.As over a local and over an object; params
// arrays; Nullable; a local function's by-reference closure; LINQ and Tuple. Through bulk moves: an array resized, an
// array of another struct type resized through its address, a span copied from a byte offset, bytes copied between
// struct types, a span of one struct type over another's memory copied. And Unsafe.As over a reference's address, read
// and written through. And types without references viewing
// ones with them: struct arrays viewed as byte arrays, a reference copied as their bytes, and an object's field
// copied through a class whose field is an integer. And the targets themselves: one
// inherited method for two types, a boxed struct, a generic virtual method, a default interface method and object's
// ToString.
//
// The cases in OutsideTheContract store or read through a re-typing Microsoft's documentation leaves undefined: an
// object as a class it is not (Unsafe.As<T>(object) is "only well-defined if the typical 'safe' casting operation (T)o
// would have succeeded"; As<TFrom, TTo> leaves "the caller's responsibility to ensure that the cast is legal"),
// references copied as bytes or integers (the unsafe code guide's write barrier rule), and stores and reads that rely
// on where the runtime puts a field: a struct holding a reference re-typed as another struct or as its field, and a
// neighbor reached by an offset from a field of a class or of a struct holding references (StructLayoutAttribute's
// remarks: for non-blittable types, Sequential "does not control the layout in managed memory"; ECMA-335 I.9.5 lets
// the runtime lay out an autolayout class "in any way it sees fit"). Desktop's result there is no
// oracle, and neither is any other answer: they compile and validate with the rest, but no test asserts what they
// return or what the flow finds at their calls (RECEIVER_TYPE_FLOW_DESIGN.md, 11.7).
public sealed class FieldFlowSoundnessCorpusTests(CorrectnessTestRunner runner)
{
    private const int Cases = 137;
    private const string Namespace = "NetWasm.Correctness.FieldFlow";
    private static readonly int[] OutsideTheContract =
        [15, 42, 100, 101, 102, 103, 104, 105, 106, 107, 108, 110, 111, 114, 115, 116, 117, 118, 119, 120, 121, 122, 123, 128, 129, 130, 131, 132, 133, 134, 135, 136];

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void CallsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "FieldFlowSoundnessCorpus",
            Namespace,
            Source,
            [.. Enumerable.Range(0, Cases).Except(OutsideTheContract)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // An audit build checks the receivers of every call made direct against the flow's set and fails loudly outside
    // it; every case inside the contract runs as on desktop. The cases run in one module, Verify(from) returning the
    // first from there that does not (plus 1000 for one that throws), or -1; each failure starts a run after it, so all
    // are listed.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void AuditedCallsMatchDesktop(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, optimization, audit: true, "Verify", target);

        var failures = new List<int>();
        for (var from = 0; from < Cases;)
        {
            var failed = ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, from, target,
                result.StaticDataEnd);
            if (failed < 0) break;
            failures.Add(failed);
            from = failed % 1000 + 1;
        }
        Assert.True(failures.Count == 0, string.Join(", ", failures));
    }

    // The flow's verdict at each call: one method where the field (or source) only ever holds receivers that run it,
    // more than one where a case stores another. A call the flow may find either way (it is allowed to be less precise,
    // as for each instantiation of a generic class) is in neither list, and so is each case outside the contract, whose
    // behavior is undefined.
    private static readonly string[] OneMethod =
    [
        "Call0", "Call1", "Call25", "Call52", "Call53", "Call55", "Call57", "Call71", "Call112", "Call113", "Call124",
        "Call125", "Call126",
    ];

    private static readonly string[] Several =
    [
        "Call2", "Call3", "Call4", "Call7", "Call8", "Call9", "Call10", "Call11", "Call12", "Call13", "Call14",
        "Call16", "Call21", "Call22", "Call23", "Call26", "Call27", "Call28", "Call29", "Call30", "Call33", "Call35",
        "Call38", "Call41", "Call43", "Call44", "Call45", "Call46", "Call47", "Call48", "Call49", "Call50", "Call51",
        "Call54", "Call56", "Call58", "Call59", "Call62", "Call68", "Call70", "Call72", "Call81", "Call88", "Call92",
        "Call93", "Call99", "Call109",
    ];

    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void TheFlowFindsOneMethodOnlyWhereEveryReceiverRunsIt(FinalWasmOptimization optimization, bool audit)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, optimization, audit, "Run", WasmTarget.Wasm32);
        var wrong = OneMethod.Where(name => Methods(result, name) > 1).Select(name => $"{name} dispatches")
            .Concat(Several.Where(name => Methods(result, name) < 2).Select(name => $"{name} runs one method"))
            .ToArray();
        Assert.True(wrong.Length == 0, string.Join(", ", wrong));
    }

    // From O1 the call names the one method where only its type can run it (final, or its type sealed), so the
    // inliner sees it, and Oz and O3 inline Scale.Apply, which reads its field first; elsewhere it names the declaration
    // and the emitter calls the method directly. An audit build keeps the declaration, checked at the call. A final
    // method is named only where no call that depends on its receivers stays in the method (not in Call124 or Call125):
    // inlining renumbers the whole method, which then keeps no receivers of its own; and only a final method with no
    // such call of its own (not Wrap126.Apply in Call126), which inlining would move into the caller.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.O3, true)]
    public void CallsNameTheOneMethodWhereOnlyItsTypeRunsIt(FinalWasmOptimization optimization, bool audit)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, optimization, audit, "Run", WasmTarget.Wasm32);
        var named = audit ? "IOp" : "Scale";

        var inlines = !audit && optimization is FinalWasmOptimization.Oz or FinalWasmOptimization.O3;
        if (inlines) Assert.Empty(Calls(result, "Call0"));
        else Assert.Equal(named, Owner(Assert.Single(Calls(result, "Call0"))));
        Assert.Equal(audit ? "Op" : "Square", Owner(Assert.Single(Calls(result, "Call1"))));
        Assert.Equal(audit ? "Gv55" : "GvA55", Owner(Assert.Single(Calls(result, "Call55"))));
        Assert.Equal("IOp", Owner(Assert.Single(Calls(result, "Call52"))));
        Assert.Equal("IOp", Owner(Assert.Single(Calls(result, "Call53"))));
        Assert.Equal("IDefault57", Owner(Assert.Single(Calls(result, "Call57"))));
        Assert.Equal("IOp", Owner(Assert.Single(Calls(result, "Call2"))));
        Assert.Equal(["IOp", "IOp"], Calls(result, "Call124").Select(Owner));
        Assert.Equal(["IOp", "IOp"], Calls(result, "Call125").Select(Owner));
        Assert.Equal("IOp", Owner(Assert.Single(Calls(result, "Call126"))));
    }

    private static CompilationResult Compile(
        TestAssets assets, FinalWasmOptimization optimization, bool audit, string entry, WasmTarget target)
    {
        var assembly = assets.CompileOptimizedUnsafeSource("FieldFlowSoundness", Source);
        return NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], Namespace + ".EntryPoint", entry, [], Target: target,
            Optimization: optimization)
        {
            ReceiverFlowAudit = audit,
        });
    }

    // The most methods one call of the named method can run: 1 for a call of a method that is not virtual or that the
    // inliner took, its dispatch site's distinct target methods otherwise.
    private static int Methods(CompilationResult result, string name)
    {
        var method = Assert.Single(result.Program.Methods.Values, method =>
            method.Method.DeclaringType.FullName == Namespace + ".EntryPoint" && method.Method.Definition.Name == name);
        var caller = method.Method.CanonicalName;
        return method.Body.Instructions
            .Where(static instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual)
            .Select(instruction => result.Program.DispatchCallSites.TryGetValue($"{caller}@{instruction.Offset:x8}",
                out var site)
                ? site.Targets.Select(static target => target.Method.CanonicalName).Distinct().Count()
                : 1)
            .DefaultIfEmpty(1)
            .Max();
    }

    private static string? Owner((int Offset, MethodInstanceModel Method) call) =>
        call.Method.DeclaringType.FullName?[(Namespace.Length + 1)..];

    // The fixture's virtual calls in the named method, as its final body makes them.
    private static (int Offset, MethodInstanceModel Method)[] Calls(CompilationResult result, string name) =>
        [.. result.Program.Methods.Values
            .Where(method => method.Method.DeclaringType.FullName == Namespace + ".EntryPoint" &&
                method.Method.Definition.Name == name)
            .SelectMany(static method => method.Body.Instructions)
            .Where(static instruction => instruction is
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value.Definition.IsVirtual: true },
            })
            .Select(static instruction => (instruction.Offset, ((CilOperand.MethodInstance)instruction.Operand).Value))];

    private static readonly string Source = $$"""
        #nullable disable
        #pragma warning disable CS0649, CS0169, CS8500
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Threading;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.FieldFlow;

        public interface IOp { int Apply(int x); }
        public sealed class AddOne : IOp { public int Apply(int x) => x + 1; }
        public sealed class Twice : IOp { public int Apply(int x) => x * 2; }
        public sealed class Scale : IOp
        {
            private readonly int _factor;
            public Scale(int factor) { _factor = factor; }
            public int Apply(int x) => x * _factor;
        }
        public abstract class Op { public abstract int Apply(int x); }
        public sealed class Square : Op { public override int Apply(int x) => x * x; }
        public sealed class Negate : Op { public override int Apply(int x) => -x; }
        public class Halve : Op { public override int Apply(int x) => x / 2; }
        public sealed class Quarter : Halve { public override int Apply(int x) => x / 4; }

        // 0: one type only, an interface whose implementation is final.
        public sealed class H0 { public IOp F = new Scale(3); }
        // 1: one type only, an override in a sealed class.
        public sealed class H1 { public Op F = new Square(); }
        // 2: a second store from another method.
        public sealed class H2 { public IOp F = new AddOne(); public void Change() => F = new Twice(); }
        // 3: a derived type's constructor overwrites what the base constructor stored.
        public class H3 { public IOp F; public H3() { F = new AddOne(); } }
        public sealed class H3D : H3 { public H3D() { F = new Twice(); } }
        // 4: a static field stored by its initializer and by a method.
        public static class S4 { public static IOp F = new AddOne(); public static void Change() => F = new Twice(); }
        // 5 and 6: one generic field, each instantiation stored a different type.
        public sealed class H5<T> { public IOp F; }
        public sealed class H6<T> where T : struct { public IOp F; }
        // 7: a struct copied by value, the copy's field stored.
        public struct S7 { public IOp F; }
        // 8: an array of structs, an element's field stored through its address.
        public struct S8 { public IOp F; }
        // 9 to 14, 27 to 29, 36: stores through the field's address.
        public sealed class H9 { public IOp F = new AddOne(); }
        public sealed class H10 { public IOp F = new AddOne(); }
        public sealed class H11 { public IOp F = new AddOne(); }
        public sealed class H12 { private IOp _f = new AddOne(); public ref IOp Slot() => ref _f; public IOp F => _f; }
        public sealed class H13 { public IOp F = new AddOne(); }
        public sealed class H14 { public IOp F = new AddOne(); }
        // 15: a store through another type's view of the object.
        public sealed class H15A { public IOp F = new AddOne(); }
        public sealed class H15B { public IOp G; }
        // 16: a readonly field stored through Unsafe.AsRef.
        public sealed class H16 { public readonly IOp F = new AddOne(); }
        // 20: an exception's field.
        public sealed class E20 : Exception { public readonly IOp Op; public E20(IOp op) { Op = op; } }
        // 21: an object initializer stores past the field initializers.
        public sealed class H21 { public IOp F = new AddOne(); public IOp P { get; set; } = new AddOne(); }
        // 22: a record's with expression.
        public sealed record R22(IOp Op);
        // 23: a base type's field stored through a derived reference.
        public class B23 { public IOp F = new AddOne(); }
        public sealed class D23 : B23 { }
        // 24: a field nothing stores.
        public sealed class H24 { public IOp F; }
        // 25: a field stored one type or left null.
        public sealed class H25 { public IOp F; }
        // 26: a clone's field stored.
        public sealed class H26 { public IOp F = new AddOne(); public H26 Copy() => (H26)MemberwiseClone(); }
        public sealed class H27 { public IOp F = new AddOne(); }
        public sealed class H28 { public IOp F = new AddOne(); }
        public sealed class H29 { public IOp F = new AddOne(); }
        // 30: a store through a pointer to the field.
        public sealed class H30 { public IOp F = new AddOne(); }
        // 32: an inline array's elements.
        [InlineArray(2)] public struct Buffer32 { private IOp _element; }
        // 33: a thread-static field.
        public static class S33 { [ThreadStatic] public static IOp F; }
        // 34: a field of a generic parameter's type, called constrained.
        public sealed class G34<T> where T : IOp { public T F; public int Call(int x) => F.Apply(x); }
        // 35: an auto-property's backing field stored through a virtual setter.
        public abstract class P35 { public abstract IOp Op { get; set; } }
        public sealed class P35A : P35 { public override IOp Op { get; set; } = new AddOne(); }
        // 36: LazyInitializer stores through the field's address.
        public sealed class H36 { public IOp F; }
        // 38: a delegate to a method that stores the field.
        public sealed class H38 { public IOp F = new AddOne(); public void SetTwice() => F = new Twice(); }
        // 41: a field of an abstract class's type, a non-final override in an unsealed class and its sealed derived class.
        public sealed class H41 { public Halve F = new Halve(); }
        // 42: a struct stored through Unsafe.As over its first field.
        public struct S42 { public IOp F; public int N; }
        // 43: a field stored a type the closure reaches only through a static readonly field.
        public static class S43 { public static readonly IOp Shared = new Twice(); }
        public sealed class H43 { public IOp F = new AddOne(); }
        // 44: one field of each of two holders, the second stored the other's.
        public sealed class H44 { public IOp F; }
        // 45: a field stored the value a virtual call returns.
        public abstract class Maker45 { public abstract IOp Make(); }
        public sealed class AddOneMaker45 : Maker45 { public override IOp Make() => new AddOne(); }
        public sealed class TwiceMaker45 : Maker45 { public override IOp Make() => new Twice(); }
        public sealed class H45 { public IOp F; }
        // 46: a field stored inside a catch handler.
        public sealed class H46 { public IOp F = new AddOne(); }
        // 47: a field stored in a finally.
        public sealed class H47 { public IOp F = new AddOne(); }
        // 48: a field stored by a struct's constructor through `this`.
        public struct S48 { public IOp F; public S48(IOp op) { F = op; } }
        // 49: a field stored the result of a cast from object.
        public sealed class H49 { public IOp F = new AddOne(); }
        // 50: Volatile.Write and Interlocked on a static field's address.
        public static class S50 { public static IOp F = new AddOne(); }

        // 51 and 52: receivers of two types that inherit one method, a third type that overrides it stored through Interlocked.
        public class Base51 : IOp { public virtual int Apply(int x) => x + 1; }
        public sealed class Left51 : Base51 { }
        public sealed class Right51 : Base51 { }
        public sealed class Over51 : Base51 { public override int Apply(int x) => x * 2; }
        public sealed class H51 { public IOp F; }
        public sealed class H52 { public IOp F; }
        // 53 and 54: a boxed struct, the field's only type, and a boxed struct stored through a generic method's box.
        public struct Inc53 : IOp { public int By; public int Apply(int x) => x + By; }
        public sealed class H53 { public IOp F = new Inc53 { By = 1 }; }
        public sealed class H54 { public IOp F = new AddOne(); }
        // 55 and 56: generic virtual methods through fields.
        public abstract class Gv55 { public abstract int Apply<T>(T x); }
        public sealed class GvA55 : Gv55 { public override int Apply<T>(T x) => x is int i ? i + 1 : -1; }
        public sealed class GvB55 : Gv55 { public override int Apply<T>(T x) => x is int i ? i * 2 : -2; }
        public sealed class H55 { public Gv55 F = new GvA55(); }
        public sealed class H56 { public Gv55 F = new GvA55(); }
        // 57 and 58: a default interface method, and a class's own implementation stored through Volatile.
        public interface IDefault57 { int Apply(int x) => x + 7; }
        public sealed class D57A : IDefault57 { }
        public sealed class D57B : IDefault57 { public int Apply(int x) => x * 3; }
        public sealed class H57 { public IDefault57 F = new D57A(); }
        public sealed class H58 { public IDefault57 F = new D57A(); }
        // 59: object's ToString through an object field.
        public sealed class H59 { public object F = new AddOne(); }
        // 62 to 67, 86, 87, 95 to 97: array elements.
        public sealed class Elements62 { public IOp[] Items; }
        // 68 and 69: parameters through a delegate and through a virtual call.
        public abstract class Runner69 { public abstract int Run(IOp op); }
        public sealed class Runner69A : Runner69 { public override int Run(IOp op) => op.Apply(5); }
        // 81: an object Activator makes for new T().
        public sealed class H81 { public IOp F; }
        // 88: a struct in a list, stored through the list's span.
        public struct S88 { public IOp F; }
        // 92: a struct field of a class field, stored through both addresses.
        public sealed class Outer92 { public S7 Inner; }
        // 93: a generic struct's field of the type argument.
        public struct Box93<T> { public T Value; }
        // 94: a static field of each instantiation of a generic class.
        public static class Cache94<T> { public static IOp F; }
        // 99: a field of an iterator's parameter copy.
        public sealed class H99 { public IOp F; }
        // 100: a field read through another type's view of an object whose own field was stored.
        public sealed class H100A { public IOp F = new AddOne(); }
        public sealed class H100B { public IOp G = new AddOne(); }
        // 101 and 102: a base class's field, and a generic class's field, stored through another type's view.
        public class Base101 { public IOp F = new AddOne(); }
        public sealed class Derived101 : Base101 { }
        public sealed class View101 { public IOp G; }
        public sealed class H102<T> { public IOp F = new AddOne(); }
        // 103 to 105: a struct's field stored through its address as a pointer, as bytes, and read as bytes.
        public struct S103 { public IOp F; }
        public struct S104 { public IOp F; }
        public struct S105 { public IOp F; }
        // 106 and 107: a field's neighbor stored through the field's address.
        public sealed class H106 { public IOp A = new AddOne(); public IOp B = new AddOne(); }
        public sealed class H107 { public IOp A = new AddOne(); public IOp B = new AddOne(); }
        // 108: a struct re-typed through its address inside a helper that takes it by reference.
        public struct S108 { public IOp F; }
        // 109: a struct read through a pointer to another struct type, with no Unsafe call.
        public struct S109A { public IOp F; }
        public struct S109B { public IOp G; }
        // 110: a field's neighbor stored through the field's address inside a helper that takes it by reference.
        public sealed class H110 { public IOp A = new AddOne(); public IOp B = new AddOne(); }
        // 111: a derived class's field stored through its base class's field's address.
        public class Base111 { public IOp A = new AddOne(); }
        public sealed class Derived111 : Base111 { public IOp B = new AddOne(); }
        // 112: a struct passed by reference and set through its own instance method keeps its field's one method.
        public struct S112 { public IOp F; public void Reset() => F = new AddOne(); }
        // 114: a struct read through a reference made from a pointer to another struct type.
        public struct S114A { public IOp F; }
        public struct S114B { public IOp G; }
        // 115: a struct read through a pointer to another struct type inside a helper that takes the pointer.
        public struct S115A { public IOp F; }
        public struct S115B { public IOp G; }
        // 116: a field stored through another type's view of an object read back from an array of their base type (a value
        // whose bound admits the view's type, and others).
        public abstract class H116 { }
        public sealed class H116A : H116 { public IOp F = new AddOne(); }
        public sealed class H116B : H116 { public IOp G = new AddOne(); }
        // 117: a struct array's element field stored through another struct array type's view.
        public struct S117A { public IOp F; }
        public struct S117B { public IOp G; }
        // 118: a field stored through another type's view of an object a cast bounds.
        public sealed class H118A { public IOp F = new AddOne(); }
        public sealed class H118B { public IOp G = new AddOne(); }
        // 119: a struct field's neighbor, of another struct type, stored through the first field's address.
        public struct S119A { public IOp F; }
        public struct S119B { public IOp G; }
        public struct P119 { public S119A X; public S119B Y; }
        // 120: a reference field reached through its pointer-sized neighbor's address, re-typed.
        public sealed class H120 { public IOp A = new AddOne(); public nint X; }
        // 121: as 119, inside a helper that takes the struct field by reference.
        public struct P121 { public S119A X; public S119B Y; }
        // 122 and 123: a reference field reached through its pointer-sized neighbor's pinned address offset as a pointer, and
        // inside a helper that takes the neighbor by reference.
        public sealed class H122 { public IOp A = new AddOne(); public nint X; }
        public sealed class H123 { public IOp A = new AddOne(); public nint X; }
        // 124 and 125: two calls in one method, each with one method, one a final method of a sealed type and one a virtual
        // method of a type that is not; in 124 the final method's call comes first, in 125 last. Naming a final method lets the
        // inliner take it, which renumbers the whole method.
        public class Open124 : IOp { public virtual int Apply(int x) => x - 1; }
        public sealed class H124 { public IOp F = new Scale(2); public IOp G = new Open124(); }
        // 126: a field's one method that calls through a field of its own (a decorator); inlined, its call would sit where the
        // field's call was.
        public sealed class Wrap126 : IOp
        {
            private readonly IOp _inner;
            public Wrap126(IOp inner) { _inner = inner; }
            public int Apply(int x) => _inner.Apply(x) + 1000;
        }
        public sealed class H126 { public IOp F = new Wrap126(new Twice()); }
        // 127: an array of structs resized: its elements are copied as bytes (Buffer.Memmove<T>), which views the struct,
        // so the flow may find its field's one type or not.
        public struct S127 { public IOp F; }
        // 128 and 129: an array of another struct type resized as this one, re-typed through its address and as an object.
        public struct S128T { public IOp F; }
        public struct S128U { public IOp G; }
        public struct S129T { public IOp F; }
        public struct S129U { public IOp G; }
        // 130: a span copied from a byte offset into an array of the same struct type: one field takes the other's value.
        public struct S130 { public IOp F; public IOp G; }
        // 131: a struct's bytes copied over another struct type's.
        public struct S131A { public IOp F; }
        public struct S131B { public IOp G; }
        // 132: a span of one struct type over another's memory, copied into an array.
        public struct S132A { public IOp F; }
        public struct S132B { public IOp G; }
        // 133: a reference's address re-typed as another class's (Unsafe.As<TFrom, TTo>), stored through.
        public sealed class H133A { public IOp F = new AddOne(); }
        public sealed class H133B { public IOp G = new AddOne(); }
        // 134: a reference's address re-typed as another class's (Unsafe.As<TFrom, TTo>), written through: the location
        // holds an object of the other class.
        public sealed class H134A { public IOp F = new AddOne(); }
        public sealed class H134B { public IOp G = new Twice(); }
        // 135: struct arrays viewed as byte arrays (Unsafe.As<byte[]>), a reference copied from one's element to the
        // other's as its bytes (the view's length is the element count, so 16 elements cover a reference's bytes).
        public struct S135A { public IOp F; }
        public struct S135B { public IOp G; }
        // 136: an object's reference field copied to another object's through a class whose field is an integer of its
        // size.
        public sealed class H136A { public IOp F = new AddOne(); }
        public sealed class H136B { public IOp G = new Twice(); }
        public sealed class Word136 { public nint W; }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call0(H0 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call1(H1 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call2(H2 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call3(H3 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call4() => S4.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call5(H5<string> h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call5Other(H5<object> h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call6(H6<int> h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call6Other(H6<long> h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call7(S7 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call8(S8[] items, int index) => items[index].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call9(H9 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call10(H10 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call11(H11 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call12(H12 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call13(H13 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call14(H14 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call15(H15A h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call16(H16 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call21(H21 h) => h.F.Apply(5) * 100 + h.P.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call22(R22 r) => r.Op.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call23(B23 b) => b.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call24(H24 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call25(H25 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call26(H26 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call27(H27 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call28(H28 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call29(H29 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call30(H30 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call33() => S33.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call35(P35 p) => p.Op.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call36(H36 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call38(H38 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call41(H41 h) => h.F.Apply(40);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call42(S42 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call43(H43 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call44(H44 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call45(H45 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call46(H46 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call47(H47 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call48(S48 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call49(H49 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call50() => S50.F.Apply(5);

            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call51(H51 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call52(H52 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call53(H53 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call54(H54 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call55(H55 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call56(H56 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call57(H57 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call58(H58 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call59(H59 h) =>
                h.F.ToString() == typeof(AddOne).ToString() ? 1 : h.F.ToString().Length;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call62(IOp[] items, int index) => items[index].Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call68(IOp op) => op.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call70(int input) => Pick70(input).Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call71() => Make71().Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call72(object value) => ((IOp)value).Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call81(H81 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call88(List<S88> items, int index) => items[index].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call92(Outer92 outer) => outer.Inner.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call93(Box93<IOp> box) => box.Value.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call94Int() => Cache94<int>.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call94String() => Cache94<string>.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call99(H99 h) => h.F.Apply(5);

            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call100(H100B h) => h.G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call101(Base101 b) => b.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call102(H102<int> h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call103(S103 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call104(S104 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call105(S105 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call106(H106 h) => h.B.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call107(H107 h) => h.B.Apply(5);

            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call108(S108 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call109(S109B s) => s.G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call110(H110 h) => h.B.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call111(Derived111 d) => d.B.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call112(ref S112 s) => s.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call113(object o) => o is IOp ? Unsafe.As<IOp>(o).Apply(5) : -1;

            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call114(S114B s) => s.G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call115(S115B s) => s.G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] private static unsafe int Peek115(void* pointer) => Call115(*(S115B*)pointer);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call116(H116A h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call117(S117A[] a) => a[0].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call118(H118A h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call119(P119 p) => p.Y.G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call120(H120 h) => h.A.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call121(P121 p) => p.Y.G.Apply(5);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Next121(ref S119A x) => Unsafe.As<S119A, S119B>(ref Unsafe.Add(ref x, 1)).G = new Twice();
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call122(H122 h) => h.A.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call123(H123 h) => h.A.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call124(H124 h) => h.F.Apply(5) * 100 + h.G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call125(H124 h) => h.G.Apply(5) * 100 + h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call126(H126 h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call127(S127[] a) => a[0].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call128(S128T[] a) => a[0].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call129(S129T[] a) => a[0].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call130(S130[] a) => a[0].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call131(ref S131B b) => b.G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call132(S132B[] b) => b[0].G.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call133(H133A h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call134(H134A h) => h.F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call135(S135A[] a) => a[0].F.Apply(5);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Call136(H136A h) => h.F.Apply(5);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static unsafe void Before123(ref nint x)
            {
                fixed (nint* p = &x) Unsafe.AsRef<IOp>(p - 1) = new Twice();
            }

            [MethodImpl(MethodImplOptions.NoInlining)] private static void Retype108(ref S108 s) => Unsafe.As<S108, IOp>(ref s) = new Twice();
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Next110(ref IOp a) => Unsafe.Add(ref a, 1) = new Twice();
            [MethodImpl(MethodImplOptions.NoInlining)] private static object Pick113(int input) => input == 113 ? new AddOne() : "text";

            [MethodImpl(MethodImplOptions.NoInlining)] private static IOp Pick70(int input) => input > 0 ? new Twice() : new AddOne();
            [MethodImpl(MethodImplOptions.NoInlining)] private static IOp Make71() => new Scale(3);
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Put54<T>(H54 h, T value) where T : IOp => h.F = value;
            [MethodImpl(MethodImplOptions.NoInlining)] private static T Create81<T>() where T : IOp, new() => new T();
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Sum(params IOp[] ops) => ops[0].Apply(5) * 100 + ops[1].Apply(5);

            private static async Task<int> Case60Async(Task<int> pending)
            {
                IOp op = new Scale(3);
                IOp other = new AddOne();
                await pending;
                var before = op.Apply(5) * 100 + other.Apply(5);
                other = new Twice();
                await pending;
                return before * 100 + other.Apply(5);
            }

            private static IEnumerable<int> Iterate61(IOp op)
            {
                yield return op.Apply(5);
                yield return op.Apply(6);
            }

            private static IEnumerable<IOp> Ops91()
            {
                yield return new AddOne();
                yield return new Twice();
            }

            private static IEnumerable<int> Iterate99(H99 h)
            {
                yield return Call99(h);
            }

            [MethodImpl(MethodImplOptions.NoInlining)] private static void SetRef(ref IOp slot, IOp value) => slot = value;
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Make(out IOp made) => made = new Twice();
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Swap<T>(ref T first, ref T second) { var held = first; first = second; second = held; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Set5<T>(H5<T> h, IOp op) => h.F = op;
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Set6<T>(H6<T> h, IOp op) where T : struct => h.F = op;
            [MethodImpl(MethodImplOptions.NoInlining)] private static object Box(object value) => value;

            private static async Task<int> Case18Async(int input)
            {
                IOp op = new AddOne();
                await Task.FromResult(input);
                if (input >= 0) op = new Twice();
                await Task.FromResult(input);
                return op.Apply(5);
            }

            private static unsafe int Case30()
            {
                var h = new H30();
                IOp twice = new Twice();
                void* pointer = Unsafe.AsPointer(ref h.F);
                Unsafe.Write(pointer, twice);
                return Call30(h);
            }

            private static int Case46(int input)
            {
                var h = new H46();
                try
                {
                    if (input > 0) throw new InvalidOperationException();
                }
                catch (InvalidOperationException)
                {
                    h.F = new Twice();
                }
                return Call46(h);
            }

            private static int Case47(int input)
            {
                var h = new H47();
                try
                {
                    if (input < 0) return 0;
                }
                finally
                {
                    h.F = new Twice();
                }
                return Call47(h);
            }

            // Desktop .NET's result for each case. The audited test runs every case in one module: Verify returns the first
            // whose result differs, that plus 1000 for one that throws, or -1. Cases outside Unsafe's contract are undefined
            // there: skipped.
            private static readonly int[] OutsideTheContract = [{{string.Join(", ", OutsideTheContract)}}];

            private static readonly int[] Desktop =
            [
                15, 25, 610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 10, 10, 610,
                1010, 610, 610, -1024, -1025, 610, 610, 610, 610, 10, 610, 610, 610, 610, 610, 10, 610, 610, -1039,
                -1040, 2010, 610, 610, 10, 610, 10, 10, 610, 610, 61006, 60610, 606, 6, 609, 6, 610, 12, 1215, 102,
                150610, 6071012, 610, 610, 610, 10, 610, 610, 610, 610, 610, 15, 610, 610, 10, 10, 10, 10, 10, 10, 10,
                610, 10, 610, 10, 610, 610, 610, 610, 610, 10, 10, 610, 610, 610, 610, 610, 1006, 10, 610, 610, 610,
                610, 610, 610, 610, 610, 610, 610, 610, 610, 610, 606, 599, 610, 610, 610, 610, 610, 610, 610, 610,
                610, 610, 1004, 410, 1010, 6, 610, 610, 610, 610, 610, 610, 610, 610, 610
            ];

            public static int Trace() => 0;

            public static int Verify(int input)
            {
                for (var index = input; index < Desktop.Length; index++)
                {
                    if (Array.IndexOf(OutsideTheContract, index) >= 0) continue;
                    try
                    {
                        if (Run(index) != Desktop[index]) return index;
                    }
                    catch (Exception)
                    {
                        return 1000 + index;
                    }
                }
                return -1;
            }

            public static int Run(int input)
            {
                try
                {
                    return Case(input);
                }
                catch (NullReferenceException)
                {
                    return -1000 - input;
                }
            }

            private static int Case(int input)
            {
                switch (input)
                {
                    case 0:
                        return Call0(new H0());
                    case 1:
                        return Call1(new H1());
                    case 2:
                    {
                        var h = new H2();
                        var before = Call2(h);
                        h.Change();
                        return before * 100 + Call2(h);
                    }
                    case 3:
                        return Call3(new H3()) * 100 + Call3(new H3D());
                    case 4:
                    {
                        var before = Call4();
                        S4.Change();
                        return before * 100 + Call4();
                    }
                    case 5:
                    {
                        var first = new H5<string>();
                        var second = new H5<object>();
                        Set5(first, new AddOne());
                        Set5(second, new Twice());
                        return Call5(first) * 100 + Call5Other(second);
                    }
                    case 6:
                    {
                        var first = new H6<int>();
                        var second = new H6<long>();
                        Set6(first, new AddOne());
                        Set6(second, new Twice());
                        return Call6(first) * 100 + Call6Other(second);
                    }
                    case 7:
                    {
                        var original = new S7 { F = new AddOne() };
                        var copy = original;
                        copy.F = new Twice();
                        return Call7(original) * 100 + Call7(copy);
                    }
                    case 8:
                    {
                        var items = new S8[2];
                        items[0].F = new AddOne();
                        items[1].F = new Twice();
                        return Call8(items, 0) * 100 + Call8(items, 1);
                    }
                    case 9:
                    {
                        var h = new H9();
                        var before = Call9(h);
                        SetRef(ref h.F, new Twice());
                        return before * 100 + Call9(h);
                    }
                    case 10:
                    {
                        var h = new H10();
                        var before = Call10(h);
                        Interlocked.Exchange(ref h.F, new Twice());
                        return before * 100 + Call10(h);
                    }
                    case 11:
                    {
                        var h = new H11();
                        var before = Call11(h);
                        Interlocked.CompareExchange(ref h.F, new Twice(), h.F);
                        return before * 100 + Call11(h);
                    }
                    case 12:
                    {
                        var h = new H12();
                        var before = Call12(h);
                        h.Slot() = new Twice();
                        return before * 100 + Call12(h);
                    }
                    case 13:
                    {
                        var h = new H13();
                        var before = Call13(h);
                        ref var slot = ref h.F;
                        slot = new Twice();
                        return before * 100 + Call13(h);
                    }
                    case 14:
                    {
                        var h = new H14();
                        var before = Call14(h);
                        Make(out h.F);
                        return before * 100 + Call14(h);
                    }
                    case 15:
                    {
                        var h = new H15A();
                        var before = Call15(h);
                        Unsafe.As<H15B>(h).G = new Twice();
                        return before * 100 + Call15(h);
                    }
                    case 16:
                    {
                        var h = new H16();
                        var before = Call16(h);
                        Unsafe.AsRef(in h.F) = new Twice();
                        return before * 100 + Call16(h);
                    }
                    case 17:
                    {
                        IOp op = new AddOne();
                        Action change = () => op = new Twice();
                        Func<int> call = () => op.Apply(5);
                        var before = call();
                        change();
                        return before * 100 + call();
                    }
                    case 18:
                        return Case18Async(input).GetAwaiter().GetResult();
                    case 19:
                    {
                        Func<int, int> first = new AddOne().Apply;
                        Func<int, int> second = new Twice().Apply;
                        var chosen = input > 0 ? second : first;
                        return ((IOp)chosen.Target).Apply(5);
                    }
                    case 20:
                    {
                        var kept = new E20(new AddOne());
                        try
                        {
                            throw new E20(new Twice());
                        }
                        catch (E20 caught)
                        {
                            return kept.Op.Apply(5) * 100 + caught.Op.Apply(5);
                        }
                    }
                    case 21:
                        return Call21(new H21 { F = new Twice(), P = new Twice() });
                    case 22:
                    {
                        var first = new R22(new AddOne());
                        var second = first with { Op = new Twice() };
                        return Call22(first) * 100 + Call22(second);
                    }
                    case 23:
                    {
                        var derived = new D23();
                        derived.F = new Twice();
                        return Call23(new B23()) * 100 + Call23(derived);
                    }
                    case 24:
                        return Call24(new H24());
                    case 25:
                    {
                        var h = new H25();
                        if (input > 100) h.F = new AddOne();
                        var stored = new H25 { F = new AddOne() };
                        return Call25(stored) * 100 + Call25(h);
                    }
                    case 26:
                    {
                        var h = new H26();
                        var copy = h.Copy();
                        copy.F = new Twice();
                        return Call26(h) * 100 + Call26(copy);
                    }
                    case 27:
                    {
                        var h = new H27();
                        var before = Call27(h);
                        Volatile.Write(ref h.F, new Twice());
                        return before * 100 + Call27(h);
                    }
                    case 28:
                    {
                        var h = new H28();
                        IOp other = new Twice();
                        var before = Call28(h);
                        Swap(ref h.F, ref other);
                        return before * 100 + Call28(h);
                    }
                    case 29:
                    {
                        var h = new H29();
                        var before = Call29(h);
                        MemoryMarshal.CreateSpan(ref h.F, 1)[0] = new Twice();
                        return before * 100 + Call29(h);
                    }
                    case 30:
                        return Case30();
                    case 31:
                    {
                        (IOp Op, int N) pair = (new AddOne(), 1);
                        var before = pair.Op.Apply(5);
                        pair.Op = new Twice();
                        return before * 100 + pair.Op.Apply(5);
                    }
                    case 32:
                    {
                        var buffer = new Buffer32();
                        buffer[0] = new AddOne();
                        buffer[1] = new Twice();
                        return buffer[0].Apply(5) * 100 + buffer[1].Apply(5);
                    }
                    case 33:
                    {
                        S33.F = new AddOne();
                        var before = Call33();
                        S33.F = new Twice();
                        return before * 100 + Call33();
                    }
                    case 34:
                    {
                        var g = new G34<IOp> { F = new AddOne() };
                        var before = g.Call(5);
                        g.F = new Twice();
                        return before * 100 + g.Call(5);
                    }
                    case 35:
                    {
                        P35 p = new P35A();
                        var before = Call35(p);
                        p.Op = new Twice();
                        return before * 100 + Call35(p);
                    }
                    case 36:
                    {
                        var h = new H36();
                        LazyInitializer.EnsureInitialized(ref h.F, () => new Twice());
                        return Call36(h);
                    }
                    case 37:
                    {
                        var values = new Dictionary<int, IOp> { [0] = new AddOne() };
                        var before = values[0].Apply(5);
                        values[0] = new Twice();
                        return before * 100 + values[0].Apply(5);
                    }
                    case 38:
                    {
                        var h = new H38();
                        Action change = h.SetTwice;
                        var before = Call38(h);
                        change();
                        return before * 100 + Call38(h);
                    }
                    case 39:
                    {
                        var h = new H25 { F = new AddOne() };
                        h.F = null;
                        return Call25(h);
                    }
                    case 40:
                    {
                        var h = new H0();
                        h.F = null;
                        return Call0(h);
                    }
                    case 41:
                    {
                        var h = new H41();
                        var before = Call41(h);
                        h.F = new Quarter();
                        return before * 100 + Call41(h);
                    }
                    case 42:
                    {
                        var s = new S42 { F = new AddOne(), N = 1 };
                        var before = Call42(s);
                        Unsafe.As<S42, IOp>(ref s) = new Twice();
                        return before * 100 + Call42(s);
                    }
                    case 43:
                    {
                        var h = new H43();
                        var before = Call43(h);
                        h.F = S43.Shared;
                        return before * 100 + Call43(h);
                    }
                    case 44:
                    {
                        var first = new H44 { F = new AddOne() };
                        var second = new H44 { F = new Twice() };
                        first.F = second.F;
                        return Call44(first);
                    }
                    case 45:
                    {
                        Maker45[] makers = [new AddOneMaker45(), new TwiceMaker45()];
                        var first = new H45 { F = makers[0].Make() };
                        var second = new H45 { F = makers[1].Make() };
                        return Call45(first) * 100 + Call45(second);
                    }
                    case 46:
                        return Case46(input);
                    case 47:
                        return Case47(input);
                    case 48:
                    {
                        var first = new S48(new AddOne());
                        var second = new S48(new Twice());
                        return Call48(first) * 100 + Call48(second);
                    }
                    case 49:
                    {
                        var h = new H49();
                        var before = Call49(h);
                        h.F = (IOp)Box(new Twice());
                        return before * 100 + Call49(h);
                    }
                    case 50:
                    {
                        var before = Call50();
                        Volatile.Write(ref S50.F, new Twice());
                        var middle = Call50();
                        Interlocked.Exchange(ref S50.F, new AddOne());
                        return (before * 100 + middle) * 100 + Call50();
                    }
                    case 51:
                    {
                        var first = new H51 { F = new Left51() };
                        var second = new H51 { F = new Right51() };
                        var before = Call51(first) * 100 + Call51(second);
                        Interlocked.Exchange(ref second.F, new Over51());
                        return before * 100 + Call51(second);
                    }
                    case 52:
                        return Call52(new H52 { F = new Left51() }) * 100 + Call52(new H52 { F = new Right51() });
                    case 53:
                        return Call53(new H53());
                    case 54:
                    {
                        var h = new H54();
                        var before = Call54(h);
                        Put54(h, new Inc53 { By = 4 });
                        return before * 100 + Call54(h);
                    }
                    case 55:
                        return Call55(new H55());
                    case 56:
                    {
                        var h = new H56();
                        IOp unused = null;
                        var before = Call56(h);
                        Gv55 other = new GvB55();
                        Swap(ref h.F, ref other);
                        return before * 100 + Call56(h) + (unused is null ? 0 : 1);
                    }
                    case 57:
                        return Call57(new H57());
                    case 58:
                    {
                        var h = new H58();
                        var before = Call58(h);
                        Volatile.Write(ref h.F, new D57B());
                        return before * 100 + Call58(h);
                    }
                    case 59:
                    {
                        var h = new H59();
                        var before = Call59(h);
                        h.F = 42;
                        return before * 100 + Call59(h);
                    }
                    case 60:
                    {
                        var pending = new TaskCompletionSource<int>();
                        var task = Case60Async(pending.Task);
                        pending.SetResult(1);
                        return task.GetAwaiter().GetResult();
                    }
                    case 61:
                    {
                        var sum = 0;
                        foreach (var value in Iterate61(new AddOne())) sum = sum * 100 + value;
                        foreach (var value in Iterate61(new Twice())) sum = sum * 100 + value;
                        return sum;
                    }
                    case 62:
                    {
                        var items = new IOp[2];
                        items[0] = new AddOne();
                        object[] view = items;
                        view[1] = new Twice();
                        return Call62(items, 0) * 100 + Call62(items, 1);
                    }
                    case 63:
                    {
                        object[] source = [new Twice()];
                        var items = new IOp[] { new AddOne() };
                        var before = Call62(items, 0);
                        Array.Copy(source, items, 1);
                        return before * 100 + Call62(items, 0);
                    }
                    case 64:
                    {
                        var list = new List<IOp> { new AddOne() };
                        list.Add(new Twice());
                        return list[0].Apply(5) * 100 + list[1].Apply(5);
                    }
                    case 65:
                    {
                        var holder = new Elements62 { Items = [new Twice()] };
                        var cloned = (IOp[])holder.Items.Clone();
                        return Call62(cloned, 0);
                    }
                    case 66:
                    {
                        var items = new IOp[] { new AddOne() };
                        var before = Call62(items, 0);
                        Span<IOp> span = items;
                        span[0] = new Twice();
                        return before * 100 + Call62(items, 0);
                    }
                    case 67:
                    {
                        var items = new IOp[] { new AddOne(), new AddOne() };
                        var before = Call62(items, 1);
                        Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(items), 1) = new Twice();
                        return before * 100 + Call62(items, 1);
                    }
                    case 68:
                    {
                        Func<IOp, int> call = Call68;
                        return Call68(new AddOne()) * 100 + call(new Twice());
                    }
                    case 69:
                    {
                        Runner69 runner = new Runner69A();
                        return runner.Run(new AddOne()) * 100 + runner.Run(new Twice());
                    }
                    case 70:
                        return Call70(input - 70) * 100 + Call70(input);
                    case 71:
                        return Call71();
                    case 72:
                        return Call72(Box(new AddOne())) * 100 + Call72(Box(new Twice()));
                    case 73:
                    {
                        var values = new Dictionary<object, object> { ["a"] = new AddOne(), ["b"] = new Twice() };
                        return (values["a"] as IOp).Apply(5) * 100 + (values["b"] as IOp).Apply(5);
                    }
                    case 74:
                    {
                        var handle = GCHandle.Alloc(new Twice());
                        var op = (IOp)handle.Target;
                        handle.Free();
                        return op.Apply(5);
                    }
                    case 75:
                    {
                        IOp kept = new Twice();
                        var weak = new WeakReference<IOp>(kept);
                        var result = weak.TryGetTarget(out var op) ? op.Apply(5) : -2;
                        GC.KeepAlive(kept);
                        return result;
                    }
                    case 76:
                    {
                        var task = Task.FromResult<IOp>(new Twice());
                        return task.Result.Apply(5);
                    }
                    case 77:
                    {
                        var source = new TaskCompletionSource<IOp>();
                        source.SetResult(new Twice());
                        return source.Task.Result.Apply(5);
                    }
                    case 78:
                    {
                        var lazy = new Lazy<IOp>(() => new Twice());
                        return lazy.Value.Apply(5);
                    }
                    case 79:
                    {
                        IOp op = Pick70(input);
                        Func<int, int> bound = op.Apply;
                        return bound(5);
                    }
                    case 80:
                    {
                        object boxed = new Twice();
                        ref var slot = ref Unsafe.As<object, IOp>(ref boxed);
                        return slot.Apply(5);
                    }
                    case 81:
                    {
                        var h = new H81 { F = Create81<AddOne>() };
                        var before = Call81(h);
                        h.F = Create81<Twice>();
                        return before * 100 + Call81(h);
                    }
                    case 82:
                        return Unsafe.As<IOp>(Box(new Twice())).Apply(5);
                    case 83:
                        return Sum(new AddOne(), new Twice());
                    case 84:
                    {
                        var maybe = (S7?)new S7 { F = new Twice() };
                        return maybe.Value.F.Apply(5);
                    }
                    case 85:
                    {
                        IOp op = new AddOne();
                        var before = op.Apply(5);
                        Change();
                        return before * 100 + op.Apply(5);
                        void Change() => op = new Twice();
                    }
                    case 86:
                    {
                        var items = new IOp[] { new AddOne() };
                        var before = Call62(items, 0);
                        ref var slot = ref items[0];
                        slot = new Twice();
                        return before * 100 + Call62(items, 0);
                    }
                    case 87:
                    {
                        var items = new IOp[] { new AddOne() };
                        var before = Call62(items, 0);
                        Interlocked.Exchange(ref items[0], new Twice());
                        return before * 100 + Call62(items, 0);
                    }
                    case 88:
                    {
                        var list = new List<S88> { new S88 { F = new AddOne() } };
                        var before = Call88(list, 0);
                        CollectionsMarshal.AsSpan(list)[0].F = new Twice();
                        return before * 100 + Call88(list, 0);
                    }
                    case 89:
                    {
                        var sum = 0;
                        foreach (var op in Ops91()) sum = sum * 100 + op.Apply(5);
                        return sum;
                    }
                    case 90:
                    {
                        var items = new IOp[] { new AddOne(), new Twice() };
                        return items.Select(op => op).Last().Apply(5);
                    }
                    case 91:
                    {
                        var tuple = Tuple.Create<IOp, int>(new Twice(), 1);
                        return tuple.Item1.Apply(5);
                    }
                    case 92:
                    {
                        var outer = new Outer92 { Inner = new S7 { F = new AddOne() } };
                        var before = Call92(outer);
                        outer.Inner.F = new Twice();
                        return before * 100 + Call92(outer);
                    }
                    case 93:
                    {
                        var box = new Box93<IOp> { Value = new AddOne() };
                        var before = Call93(box);
                        box.Value = new Twice();
                        return before * 100 + Call93(box);
                    }
                    case 94:
                    {
                        Cache94<int>.F = new AddOne();
                        Cache94<string>.F = new Twice();
                        return Call94Int() * 100 + Call94String();
                    }
                    case 95:
                    {
                        var source = new S8[] { new S8 { F = new Twice() } };
                        var copy = new S8[] { new S8 { F = new AddOne() } };
                        var before = Call8(copy, 0);
                        Array.Copy(source, copy, 1);
                        return before * 100 + Call8(copy, 0);
                    }
                    case 96:
                    {
                        var items = new IOp[] { new AddOne() };
                        var before = Call62(items, 0);
                        Array.Fill<IOp>(items, new Twice());
                        return before * 100 + Call62(items, 0);
                    }
                    case 97:
                    {
                        var items = new IOp[] { new Twice() };
                        Array.Resize(ref items, 2);
                        items[1] = new AddOne();
                        return Call62(items, 0) * 100 + Call62(items, 1);
                    }
                    case 98:
                    {
                        var copy = new S8[1];
                        new S8[] { new S8 { F = new Twice() } }.AsSpan().CopyTo(copy);
                        return Call8(copy, 0);
                    }
                    case 99:
                    {
                        var sum = 0;
                        foreach (var value in Iterate99(new H99 { F = new AddOne() })) sum = sum * 100 + value;
                        foreach (var value in Iterate99(new H99 { F = new Twice() })) sum = sum * 100 + value;
                        return sum;
                    }
                    case 100:
                    {
                        var h = new H100A();
                        h.F = new Twice();
                        return Call100(new H100B()) * 100 + Call100(Unsafe.As<H100B>(h));
                    }
                    case 101:
                    {
                        var derived = new Derived101();
                        var before = Call101(derived);
                        Unsafe.As<View101>(derived).G = new Twice();
                        return before * 100 + Call101(derived);
                    }
                    case 102:
                    {
                        var h = new H102<int>();
                        var before = Call102(h);
                        Unsafe.As<View101>(h).G = new Twice();
                        return before * 100 + Call102(h);
                    }
                    case 103:
                    {
                        var s = new S103 { F = new AddOne() };
                        var before = Call103(s);
                        IOp twice = new Twice();
                        unsafe { Unsafe.Write(Unsafe.AsPointer(ref s), twice); }
                        return before * 100 + Call103(s);
                    }
                    case 104:
                    {
                        var s = new S104 { F = new AddOne() };
                        var before = Call104(s);
                        IOp twice = new Twice();
                        Unsafe.WriteUnaligned(ref Unsafe.As<S104, byte>(ref s), twice);
                        return before * 100 + Call104(s);
                    }
                    case 105:
                    {
                        var s = new S105 { F = new Twice() };
                        var read = Unsafe.ReadUnaligned<IOp>(ref Unsafe.As<S105, byte>(ref s));
                        return Call105(new S105 { F = new AddOne() }) * 100 + read.Apply(5);
                    }
                    case 106:
                    {
                        var h = new H106();
                        var before = Call106(h);
                        MemoryMarshal.CreateSpan(ref h.A, 2)[1] = new Twice();
                        return before * 100 + Call106(h);
                    }
                    case 107:
                    {
                        var h = new H107();
                        var before = Call107(h);
                        Unsafe.Add(ref h.A, 1) = new Twice();
                        return before * 100 + Call107(h);
                    }
                    case 108:
                    {
                        var s = new S108 { F = new AddOne() };
                        var before = Call108(s);
                        Retype108(ref s);
                        return before * 100 + Call108(s);
                    }
                    case 109:
                    {
                        var a = new S109A { F = new Twice() };
                        var before = Call109(new S109B { G = new AddOne() });
                        unsafe
                        {
                            var b = (S109B*)&a;
                            return before * 100 + Call109(*b);
                        }
                    }
                    case 110:
                    {
                        var h = new H110();
                        var before = Call110(h);
                        Next110(ref h.A);
                        return before * 100 + Call110(h);
                    }
                    case 111:
                    {
                        var d = new Derived111();
                        var before = Call111(d);
                        Unsafe.Add(ref d.A, 1) = new Twice();
                        return before * 100 + Call111(d);
                    }
                    case 112:
                    {
                        var s = new S112();
                        s.Reset();
                        return Call112(ref s) * 100 + Call112(ref s);
                    }
                    case 113:
                        return Call113(Pick113(input)) * 100 + Call113(Pick113(0));
                    case 114:
                    {
                        var a = new S114A { F = new Twice() };
                        var before = Call114(new S114B { G = new AddOne() });
                        unsafe
                        {
                            ref var b = ref *(S114B*)&a;
                            return before * 100 + Call114(b);
                        }
                    }
                    case 115:
                    {
                        var a = new S115A { F = new Twice() };
                        var before = Call115(new S115B { G = new AddOne() });
                        unsafe
                        {
                            return before * 100 + Peek115(&a);
                        }
                    }
                    case 116:
                    {
                        H116[] box = [new H116A(), new H116B()];
                        var before = Call116((H116A)box[0]);
                        Unsafe.As<H116B>(box[input - 116]).G = new Twice();
                        return before * 100 + Call116((H116A)box[0]);
                    }
                    case 117:
                    {
                        S117A[] a = [new S117A { F = new AddOne() }];
                        var before = Call117(a);
                        Unsafe.As<S117B[]>(a)[0].G = new Twice();
                        return before * 100 + Call117(a);
                    }
                    case 118:
                    {
                        object[] box = [new H118A(), new H118B()];
                        var h = (H118A)box[input - 118];
                        var before = Call118(h);
                        Unsafe.As<H118B>(h).G = new Twice();
                        return before * 100 + Call118(h);
                    }
                    case 119:
                    {
                        var p = new P119 { X = new S119A { F = new AddOne() }, Y = new S119B { G = new AddOne() } };
                        var before = Call119(p);
                        Unsafe.Add(ref p.X, 1) = new S119A { F = new Twice() };
                        return before * 100 + Call119(p);
                    }
                    case 120:
                    {
                        var h = new H120();
                        var before = Call120(h);
                        Unsafe.Subtract(ref Unsafe.As<nint, IOp>(ref h.X), 1) = new Twice();
                        return before * 100 + Call120(h);
                    }
                    case 121:
                    {
                        var p = new P121 { X = new S119A { F = new AddOne() }, Y = new S119B { G = new AddOne() } };
                        var before = Call121(p);
                        Next121(ref p.X);
                        return before * 100 + Call121(p);
                    }
                    case 122:
                    {
                        var h = new H122();
                        var before = Call122(h);
                        unsafe
                        {
                            fixed (nint* x = &h.X) Unsafe.AsRef<IOp>(x - 1) = new Twice();
                        }
                        return before * 100 + Call122(h);
                    }
                    case 123:
                    {
                        var h = new H123();
                        var before = Call123(h);
                        Before123(ref h.X);
                        return before * 100 + Call123(h);
                    }
                    case 124:
                        return Call124(new H124());
                    case 125:
                        return Call125(new H124());
                    case 126:
                        return Call126(new H126());
                    case 127:
                    {
                        S127[] a = [new S127 { F = new AddOne() }];
                        Array.Resize(ref a, 2);
                        return Call127(a);
                    }
                    case 128:
                    {
                        var before = Call128([new S128T { F = new AddOne() }]);
                        S128U[] u = [new S128U { G = new Twice() }];
                        ref var t = ref Unsafe.As<S128U[], S128T[]>(ref u);
                        Array.Resize(ref t, 2);
                        return before * 100 + Call128(t);
                    }
                    case 129:
                    {
                        var before = Call129([new S129T { F = new AddOne() }]);
                        S129U[] u = [new S129U { G = new Twice() }];
                        var t = Unsafe.As<S129T[]>(u);
                        Array.Resize(ref t, 2);
                        return before * 100 + Call129(t);
                    }
                    case 130:
                    {
                        S130[] a = [new S130 { F = new AddOne(), G = new Twice() }, new S130 { F = new AddOne(), G = new AddOne() }];
                        S130[] b = [new S130 { F = new AddOne(), G = new AddOne() }];
                        var before = Call130(b);
                        MemoryMarshal.CreateSpan(ref Unsafe.AddByteOffset(ref a[0], IntPtr.Size), 1).CopyTo(b);
                        return before * 100 + Call130(b);
                    }
                    case 131:
                    {
                        var a = new S131A { F = new Twice() };
                        var b = new S131B { G = new AddOne() };
                        var before = Call131(ref b);
                        Unsafe.CopyBlockUnaligned(ref Unsafe.As<S131B, byte>(ref b), ref Unsafe.As<S131A, byte>(ref a),
                            (uint)Unsafe.SizeOf<S131A>());
                        return before * 100 + Call131(ref b);
                    }
                    case 132:
                    {
                        var a = new S132A { F = new Twice() };
                        S132B[] b = [new S132B { G = new AddOne() }];
                        var before = Call132(b);
                        MemoryMarshal.CreateSpan(ref Unsafe.As<S132A, S132B>(ref a), 1).CopyTo(b);
                        return before * 100 + Call132(b);
                    }
                    case 133:
                    {
                        var h = new H133A();
                        var before = Call133(h);
                        Unsafe.As<H133A, H133B>(ref h).G = new Twice();
                        return before * 100 + Call133(h);
                    }
                    case 134:
                    {
                        var h = new H134A();
                        var before = Call134(h);
                        Unsafe.As<H134A, H134B>(ref h) = new H134B();
                        return before * 100 + Call134(h);
                    }
                    case 135:
                    {
                        var a = new S135A[16];
                        for (var index = 0; index < a.Length; index++) a[index].F = new AddOne();
                        var b = new S135B[16];
                        b[0].G = new Twice();
                        var before = Call135(a);
                        Unsafe.As<byte[]>(b).AsSpan(0, IntPtr.Size).CopyTo(Unsafe.As<byte[]>(a).AsSpan(0, IntPtr.Size));
                        return before * 100 + Call135(a);
                    }
                    case 136:
                    {
                        var h = new H136A();
                        var before = Call136(h);
                        Unsafe.As<Word136>(h).W = Unsafe.As<Word136>(new H136B()).W;
                        return before * 100 + Call136(h);
                    }
                    default:
                        return -1;
                }
            }
        }
        """;
}
