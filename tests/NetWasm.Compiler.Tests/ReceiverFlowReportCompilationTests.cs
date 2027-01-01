// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The receiver flow analysis's report (RECEIVER_TYPE_FLOW_DESIGN.md, step A) over a program dispatched by flow.
// Enumerable.Select calls the generic virtual Iterator<TSource>.Select<TResult> on its source: admitting every
// constructed Iterator<string> at each Select<string, R> call would instantiate K x M overrides for K sources selected
// into string and M selects from string. Each select here takes one source, so a call's targets do not grow with K.
public sealed class ReceiverFlowReportCompilationTests
{
    private static readonly string[] Elements = ["int", "long", "short", "byte", "double", "float"];

    [Fact]
    public void AProgramHasEachSelectsOwnTargets()
    {
        var (fewInProgram, fewByFlow) = SelectTargets(3);
        var (manyInProgram, manyByFlow) = SelectTargets(6);

        Assert.Equal(fewInProgram, manyInProgram);
        Assert.Equal(fewByFlow, fewInProgram);
        Assert.Equal(manyByFlow, manyInProgram);
    }

    // A compile that fails validation (NW1009 here: the local time zone's file reader needs a world this compile does
    // not select) still leaves the receiver flow report, written before the program is validated.
    [Fact]
    public void ACompileThatFailsValidationStillLeavesTheReport()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowFailedValidationFixture", """
            public static class EntryPoint
            {
                public static int Run(int input) => System.TimeZoneInfo.Local.BaseUtcOffset.Hours + input;
            }
            """);
        var trace = Path.Combine(assets.Directory, "failed-validation.jsonl");

        var failure = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace,
            Optimization: FinalWasmOptimization.Oz)));

        Assert.Equal(DiagnosticCode.ComponentContract, failure.Diagnostic.Code);
        Assert.True(File.Exists(trace + ".passes/03-receiver-flow.json"), "the failed compile left no receiver flow report");
    }

    // The report names each layout whose fields an address offset from one of its fields may reach, and why: here
    // Pair, whose field's address is offset. A re-typing of another class (Unsafe.As<Other> of a Pair, outside its
    // contract) views nothing: the flow trusts the declared type.
    [Fact]
    public void TheReportNamesEachLayoutAViewOrAnOffsetReaches()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowViewFixture", """
            using System.Runtime.CompilerServices;

            public interface IOp { int Apply(int x); }
            public sealed class AddOne : IOp { public int Apply(int x) => x + 1; }
            public sealed class Twice : IOp { public int Apply(int x) => x * 2; }
            public sealed class Pair { public IOp A = new AddOne(); public IOp B = new AddOne(); }
            public sealed class Other { public IOp G = new AddOne(); }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var pair = new Pair();
                    Unsafe.Add(ref pair.A, input) = new Twice();
                    if (input > 1) Unsafe.As<Other>(new Pair()).G = new Twice();
                    return pair.B.Apply(5) + new Other().G.Apply(5);
                }
            }
            """);
        var views = ViewedLayouts(assets, assembly, "views", input: 1, expected: 16)
            .Where(static view => view.StartsWith("[ReceiverFlowViewFixture]", System.StringComparison.Ordinal))
            .ToArray();

        Assert.StartsWith("[ReceiverFlowViewFixture]Pair: offset of ", Assert.Single(views));
    }

    // Unsafe.As<TFrom, TTo> of two structs views each as the other, so the report names both layouts. A program's own
    // System.Runtime.CompilerServices.Unsafe, such as a polyfill, does whatever it wrote: its As views nothing, and the
    // store through it lands where it put it, as on desktop.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void OnlyCoreLibsUnsafeAsViewsItsStructs(bool ownUnsafe, int expected)
    {
        using var assets = TestAssets.Create();
        var namesake = ownUnsafe ? """
            namespace System.Runtime.CompilerServices
            {
                public static class Unsafe
                {
                    public static ref TTo As<TFrom, TTo>(ref TFrom source) => ref Cell<TTo>.Value;
                }

                public static class Cell<T> { public static T Value = default!; }
            }
            """ : "";
        var assembly = assets.CompileSource("ReceiverFlowNamesakeFixture", $$"""
            #pragma warning disable CS0436
            {{namesake}}
            public struct Left { public object A; }
            public struct Right { public object B; }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var left = new Left { A = input };
                    System.Runtime.CompilerServices.Unsafe.As<Left, Right>(ref left).B = "x";
                    return left.A is int value ? value + 1 : 0;
                }
            }
            """);
        var views = ViewedLayouts(assets, assembly, ownUnsafe ? "own-unsafe" : "corelib-unsafe", input: 1, expected)
            .Where(static view => view.StartsWith("[ReceiverFlowNamesakeFixture]", System.StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(!ownUnsafe, views.Length > 0);
    }

    // A receiver that arrives under more bounds than a node keeps is bounded by the types they all require: here nine
    // viewed fields of nine unrelated interfaces, so none, and the report lists the call as dispatching over any type.
    // The call runs as on desktop.
    [Fact]
    public void ACallPastTheBoundCapDispatchesOverAnyType()
    {
        var interfaces = Enumerable.Range(0, ReceiverFlowGraph.MaximumBounds + 1).Select(static index => $"I{index}").ToArray();
        var source = $$"""
            using System.Runtime.CompilerServices;

            {{string.Join("\n", interfaces.Select(static name => $"public interface {name} {{ }}"))}}
            public sealed class Op : {{string.Join(", ", interfaces)}}
            {
                public override int GetHashCode() => 7;
            }
            public sealed class Fields
            {
                {{string.Join("\n    ", interfaces.Select(static name => $"public {name} F{name} = new Op();"))}}
            }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var fields = new Fields();
                    Unsafe.Add(ref fields.FI0, input) = new Op();
                    object any = input switch
                    {
                        {{string.Join("\n            ", interfaces.Select(static (name, index) => $"{index} => fields.F{name},"))}}
                        _ => fields.FI1,
                    };
                    return any.GetHashCode();
                }
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowBoundCapFixture", source);

        using var report = Report(assets, assembly, "bound-cap", input: 0, expected: 7);

        var bounds = report.RootElement.GetProperty("boundedSites").EnumerateArray()
            .Where(static site => site.GetProperty("site").GetString()!.Contains("ReceiverFlowBoundCapFixture",
                System.StringComparison.Ordinal))
            .SelectMany(static site => site.GetProperty("bounds").EnumerateArray().Select(static bound => bound.GetString()!));
        Assert.Contains($"any type: more than {ReceiverFlowGraph.MaximumBounds} bounds", bounds);
    }

    // Unsafe.As<T> of values the flow does not follow (array elements object and an interface bound) is trusted to
    // give a T (RECEIVER_TYPE_FLOW_DESIGN.md, 11.7): no type's fields are viewed, not even T's, and stores through it
    // reach T's fields, so the calls through Other's field, stored through the re-typed elements, run Twice as on
    // desktop, while Pair's and Unrelated's, which only AddOne reaches, are not made less precise by them.
    [Fact]
    public void ARetypingOfAValueTheFlowDoesNotFollowViewsNothing()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowRetypingFixture", """
            using System.Runtime.CompilerServices;

            public interface IOp { int Apply(int x); }
            public sealed class AddOne : IOp { public int Apply(int x) => x + 1; }
            public sealed class Twice : IOp { public int Apply(int x) => x * 2; }
            public interface IHolder { }
            public sealed class Pair : IHolder { public IOp A = new AddOne(); }
            public sealed class Other : IHolder { public IOp G = new AddOne(); }
            public sealed class Unrelated { public IOp F = new AddOne(); }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    object[] objects = [new Pair(), new Other()];
                    IHolder[] holders = [new Pair(), new Other()];
                    Unsafe.As<Other>(objects[input]).G = new Twice();
                    Unsafe.As<Other>(holders[input]).G = new Twice();
                    return ((Other)objects[1]).G.Apply(5) * 100 + ((Other)holders[1]).G.Apply(5) * 10 +
                        new Unrelated().F.Apply(5) + ((Pair)objects[0]).A.Apply(0);
                }
            }
            """);
        var views = ViewedLayouts(assets, assembly, "retyping", input: 1, expected: 1107);

        Assert.DoesNotContain(views, static view => view.StartsWith("[ReceiverFlowRetypingFixture]", System.StringComparison.Ordinal));
    }

    // A delegate of a type the invoke's does not admit (an Action re-typed as an Action<object>, as an offset address's
    // pooled fields can carry one) is an invoke of a delegate the analysis does not follow: its target takes no
    // argument where the invoke passes one, so the flow connects none. An object that is no delegate at all is one too.
    // The call made with the real delegate runs as on desktop.
    [Fact]
    public void AnInvokeReachedByADelegateOfAnotherTypeDoesNotFollowIt()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowConfusedDelegateFixture", """
            using System;
            using System.Runtime.CompilerServices;

            public sealed class Holder { public int Count; public void Bump() => Count++; }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var holder = new Holder();
                    Action<object?> call = input switch
                    {
                        1 => Unsafe.As<Action<object?>>(new Action(holder.Bump)),
                        2 => Unsafe.As<Action<object?>>(new Holder()),
                        _ => static state => ((Holder)state!).Count += 10,
                    };
                    if (input == 0) call(holder);
                    return holder.Count;
                }
            }
            """);

        ViewedLayouts(assets, assembly, "confused-delegate", input: 0, expected: 10);
    }

    // A value bounded by string is a string: a view of it as a char array reads a string's characters, which hold no
    // references, so no other type's fields are viewed.
    [Fact]
    public void AViewOfAValueBoundedByStringViewsNoOtherType()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowStringBoundFixture", """
            using System.Runtime.CompilerServices;

            public interface IOp { int Apply(int x); }
            public sealed class AddOne : IOp { public int Apply(int x) => x + 1; }
            public sealed class Unrelated { public IOp F = new AddOne(); }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    string[] names = ["first", "second"];
                    var characters = Unsafe.As<char[]>(names[input]);
                    return new Unrelated().F.Apply(5) + (characters is null ? 1 : 0);
                }
            }
            """);
        var views = ViewedLayouts(assets, assembly, "string-bound", input: 1, expected: 6);

        Assert.DoesNotContain(views, static view => view.StartsWith("[ReceiverFlowStringBoundFixture]", System.StringComparison.Ordinal));
    }

    // A reference copied as a number (Unsafe.As<object, nint>) into a field read as a Box reaches the data references
    // location, which is claimed for Box: the claim is trusted to give a Box, as a re-typing's result is, so neither Box
    // nor Other is viewed (an Other there is outside the contract: the program only compiles and validates).
    [Fact]
    public void AReferenceCopiedAsDataViewsNothing()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowDataFixture", """
            using System.Runtime.CompilerServices;

            public interface IOp { int Apply(int x); }
            public sealed class AddOne : IOp { public int Apply(int x) => x + 1; }
            public sealed class Twice : IOp { public int Apply(int x) => x * 2; }
            public sealed class Box { public IOp Op = new AddOne(); }
            public sealed class Other { public IOp G = new Twice(); }
            public struct Cell { public Box Item; }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var cell = new Cell { Item = new Box() };
                    object source = input == 0 ? new Other() : new Box();
                    Unsafe.As<Box, nint>(ref cell.Item) = Unsafe.As<object, nint>(ref source);
                    return cell.Item.Op.Apply(5);
                }
            }
            """);
        var trace = Path.Combine(assets.Directory, "data.jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace,
            Optimization: FinalWasmOptimization.Oz));

        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        // Cell may still be viewed for its field's address, which the copy takes (an offset view); the types the data is
        // read and written as are not.
        Assert.DoesNotContain(report.RootElement.GetProperty("viewedLayouts").EnumerateArray(), static view =>
            view.GetString()!.StartsWith("[ReceiverFlowDataFixture]Box", System.StringComparison.Ordinal) ||
            view.GetString()!.StartsWith("[ReceiverFlowDataFixture]Other", System.StringComparison.Ordinal));
    }

    // A non-virtual async method that cannot suspend passes its reference result to a direct caller as the call's value
    // (RuntimeAsync.CompleteReturning and TakeReturned): a T in its Task<T> return, which the compiler both produces and
    // consumes. CoreLib re-types no object there, so the report warns of none and views no layout for it, and the calls on
    // the awaited results reach the types they were made as.
    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void AnAwaitedReferenceResultIsNotReTyped(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("ReceiverFlowAwaitedResultFixture", """
            using System.Threading.Tasks;

            public abstract class Shape { public abstract int Area(); }
            public sealed class Square : Shape { public override int Area() => 4; }
            public sealed class Circle : Shape { public override int Area() => 3; }
            public interface INamed { int Length(); }
            public sealed class Tag : INamed { public int Length() => 5; }
            public static class EntryPoint
            {
                private static async Task<Shape> Make(int k) => k == 0 ? new Square() : new Circle();
                private static async Task<INamed> Named() => new Tag();
                private static async Task<int> Measure(int k) => (await Make(k)).Area() * 10 + (await Named()).Length();
                public static int Run(int input) => Measure(input).GetAwaiter().GetResult();
            }
            """, TestAssets.RepositorySdkVersion, "latest", optimize: true, features: ["runtime-async=on"]);
        var trace = Path.Combine(assets.Directory, "awaited.jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace, Optimization: optimization));

        Assert.Equal([45, 35], [
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd),
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32, result.StaticDataEnd),
        ]);
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        Assert.DoesNotContain(report.RootElement.GetProperty("reinterpretationWarnings").EnumerateArray(),
            static warning => warning.GetString()!.Contains("ReceiverFlowAwaitedResultFixture", StringComparison.Ordinal));
        Assert.DoesNotContain(report.RootElement.GetProperty("viewedLayouts").EnumerateArray(),
            static view => view.GetString()!.Contains("ReceiverFlowAwaitedResultFixture", StringComparison.Ordinal));
    }

    private static string[] ViewedLayouts(TestAssets assets, string assembly, string name, int input, int expected)
    {
        using var report = Report(assets, assembly, name, input, expected);
        return [.. report.RootElement.GetProperty("viewedLayouts").EnumerateArray().Select(static view => view.GetString()!)];
    }

    private static JsonDocument Report(TestAssets assets, string assembly, string name, int input, int expected)
    {
        var trace = Path.Combine(assets.Directory, name + ".jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace,
            Optimization: FinalWasmOptimization.Oz));

        Assert.Equal(expected, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32,
            result.StaticDataEnd));
        return JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
    }

    // Unsafe.Read and Unsafe.Copy view memory as their struct (as calls without optimization, as the loads and copies
    // they inline to with it), Unsafe.AsRef of a reference views nothing, and an offset static field's address may
    // reach the other statics of its type: the report names each, and the calls through them run as on desktop.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, "Read of ", "Copy of ")]
    [InlineData(FinalWasmOptimization.Oz, "pointer in ", "pointer in ")]
    public void TheReportNamesUnsafeReadsCopiesAndOffsetStatics(FinalWasmOptimization optimization, string read, string copy)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileUnsafeSource("ReceiverFlowUnsafeViewFixture", """
            using System.Runtime.CompilerServices;

            public interface IOp { int Apply(int x); }
            public sealed class AddOne : IOp { public int Apply(int x) => x + 1; }
            public sealed class Twice : IOp { public int Apply(int x) => x * 2; }
            public struct Cell { public IOp Op; }
            public struct Loaded { public IOp Op; }
            public struct Copied { public IOp Op; }
            public struct Plain { public IOp Op; }
            public static class Statics { public static IOp First = new AddOne(); public static IOp Second = new AddOne(); }
            public static unsafe class EntryPoint
            {
                public static int Run(int input)
                {
                    var cell = new Cell { Op = new Twice() };
                    void* pointer = Unsafe.AsPointer(ref cell);
                    var loaded = Unsafe.Read<Loaded>(pointer);
                    var copied = new Copied { Op = new AddOne() };
                    Unsafe.Copy(ref copied, pointer);
                    var plain = new Plain { Op = new AddOne() };
                    ref readonly var same = ref Unsafe.AsRef(in plain);
                    Unsafe.Add(ref Statics.First, input) = new Twice();
                    return loaded.Op.Apply(5) * 1000 + copied.Op.Apply(5) * 100 + same.Op.Apply(5) * 10 +
                        Statics.First.Apply(1) + Statics.Second.Apply(0);
                }
            }
            """);
        var trace = Path.Combine(assets.Directory, "unsafe-views.jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace, Optimization: optimization));

        Assert.Equal(11063, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32,
            result.StaticDataEnd));
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        var views = report.RootElement.GetProperty("viewedLayouts").EnumerateArray()
            .Select(static view => view.GetString()!)
            .Where(static view => view.Contains("[ReceiverFlowUnsafeViewFixture]", System.StringComparison.Ordinal))
            .ToArray();
        Assert.Contains(views, view => view.StartsWith("[ReceiverFlowUnsafeViewFixture]Loaded: " + read,
            System.StringComparison.Ordinal));
        Assert.Contains(views, view => view.StartsWith("[ReceiverFlowUnsafeViewFixture]Copied: " + copy,
            System.StringComparison.Ordinal));
        Assert.Contains(views, static view => view.StartsWith("statics of [ReceiverFlowUnsafeViewFixture]Statics: offset of ",
            System.StringComparison.Ordinal));
        Assert.DoesNotContain(views, static view => view.StartsWith("[ReceiverFlowUnsafeViewFixture]Plain: ",
            System.StringComparison.Ordinal));
    }

    // A block that ends in a void call and falls into a join passes its stack on as it is: a value it carries keeps
    // its receivers, so the virtual call after the join dispatches only to what reached it. The summarizer pushed a
    // value for the void call, so the heights differed at the join and the value lost its receivers.
    [Fact]
    public void AVoidCallEndingABlockKeepsTheValuesItCarriesIntoAJoin()
    {
        using var assets = TestAssets.Create();
        var assembly = Path.Combine(assets.Directory, "VoidCallJoin.dll");
        File.WriteAllBytes(assembly, VoidCallJoinAssembly());
        var trace = Path.Combine(assets.Directory, "void-call-join.jsonl");

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], WasmTarget.Wasm32,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            DiagnosticTracePath: trace, ProjectDirectory: assets.Directory, Optimization: FinalWasmOptimization.Oz));

        Assert.Equal(4, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            result.StaticDataEnd));
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        var joins = report.RootElement.GetProperty("boundedSites").EnumerateArray()
            .Where(static site => site.GetProperty("site").GetString()!.Contains("EntryPoint", System.StringComparison.Ordinal))
            .SelectMany(static site => site.GetProperty("bounds").EnumerateArray())
            .Where(static bound => bound.GetString()!.Contains("stack height differs", System.StringComparison.Ordinal))
            .ToArray();
        Assert.Empty(joins);
    }

    // Run(input): new Square(); if (input != 0) Nop(); then Area() on the Square across the join. Circle is allocated
    // too, so a lost receiver would dispatch to both.
    private static byte[] VoidCallJoinAssembly()
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName("VoidCallJoin"), typeof(object).Assembly);
        var module = builder.DefineDynamicModule("VoidCallJoin.dll");
        var shape = module.DefineType("Shape", TypeAttributes.Public | TypeAttributes.Abstract);
        var shapeConstructor = shape.DefineDefaultConstructor(MethodAttributes.Family);
        var area = shape.DefineMethod("Area", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Abstract |
            MethodAttributes.NewSlot | MethodAttributes.HideBySig, typeof(int), Type.EmptyTypes);
        TypeBuilder Derived(string name, int value, out ConstructorBuilder constructor)
        {
            var type = module.DefineType(name, TypeAttributes.Public | TypeAttributes.Sealed, shape);
            constructor = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);
            var il = constructor.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, shapeConstructor);
            il.Emit(OpCodes.Ret);
            var method = type.DefineMethod("Area", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                typeof(int), Type.EmptyTypes);
            il = method.GetILGenerator();
            il.Emit(OpCodes.Ldc_I4, value);
            il.Emit(OpCodes.Ret);
            type.DefineMethodOverride(method, area);
            return type;
        }
        var square = Derived("Square", 4, out var squareConstructor);
        var circle = Derived("Circle", 9, out var circleConstructor);
        var entry = module.DefineType("EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var keep = entry.DefineField("Keep", shape, FieldAttributes.Public | FieldAttributes.Static);
        var nop = entry.DefineMethod("Nop", MethodAttributes.Public | MethodAttributes.Static, typeof(void), Type.EmptyTypes);
        nop.SetImplementationFlags(MethodImplAttributes.NoInlining);
        nop.GetILGenerator().Emit(OpCodes.Ret);
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        var code = run.GetILGenerator();
        var join = code.DefineLabel();
        code.Emit(OpCodes.Newobj, circleConstructor);
        code.Emit(OpCodes.Stsfld, keep);
        code.Emit(OpCodes.Newobj, squareConstructor);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Brfalse, join);
        code.Emit(OpCodes.Call, nop);
        code.MarkLabel(join);
        code.Emit(OpCodes.Callvirt, area);
        code.Emit(OpCodes.Ret);
        shape.CreateType();
        square.CreateType();
        circle.CreateType();
        entry.CreateType();
        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }

    // The most targets one Select<string, R> call has in the program and by flow, with K sources and K selects.
    private static (int InProgram, int ByFlow) SelectTargets(int count)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource($"ReceiverFlowSelectFixture{count}", Source(count));
        var trace = Path.Combine(assets.Directory, "receiver-flow.jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace,
            // Inlined or fused, the calls are direct ones.
            Optimization: FinalWasmOptimization.Oz, OptimizationOverrides: new(ManagedMethodInlining: ManagedMethodInlining.Disabled)));

        Assert.Equal(count * 2 + 3, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3,
            WasmTarget.Wasm32, result.StaticDataEnd));
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        var selects = report.RootElement.GetProperty("genericVirtualSites").EnumerateArray()
            .Where(static site => site.GetProperty("declaration").GetString() is { } declaration &&
                declaration.Contains("Iterator`1<primitive:string>", System.StringComparison.Ordinal) &&
                declaration.Contains("]R", System.StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(count, selects.Length);
        Assert.All(selects, static site => Assert.True(site.GetProperty("precise").GetBoolean(), site.ToString()));
        return (selects.Max(static site => site.GetProperty("targetsToday").GetInt32()),
            selects.Max(static site => site.GetProperty("targetsByFlow").GetInt32()));
    }

    private static string Source(int count)
    {
        var source = new StringBuilder("""
            using System.Collections.Generic;
            using System.Linq;

            """);
        for (var index = 0; index < count; index++)
        {
            source.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"public sealed class R{index} {{ public R{index}(string s) {{ S = s; }} public string S {{ get; }} }}");
        }
        source.AppendLine("public static class EntryPoint {");
        for (var index = 0; index < count; index++)
        {
            source.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"    private static IEnumerable<string> S{index}(int n) => new List<{Elements[index]}> {{ ({Elements[index]})n, 2 }}.Select(x => x.ToString());");
        }
        source.AppendLine("    public static int Run(int input) { var total = input;");
        for (var index = 0; index < count; index++)
        {
            source.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"        total += S{index}(input).Select(s => new R{index}(s)).Count();");
        }
        source.AppendLine("        return total; } }");
        return source.ToString();
    }
}
