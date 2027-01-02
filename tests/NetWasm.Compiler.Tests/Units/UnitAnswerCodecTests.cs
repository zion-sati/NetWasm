// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A store keeps each recorded answer's value; reading it back and writing it again must
// give the bytes kept, for every kind the early cutoff replays.
public sealed class UnitAnswerCodecTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void EveryKeptAnswerReadsBackAsItWasWritten(WasmTarget target, bool stackTrace)
    {
        using var assets = TestAssets.Create();
        const string Name = "answers";
        var memory = new UnitStoreMemory();
        var options = new CompilerOptions(assets.CompileOptimizedSource("UnitAnswers", CompiledUnitRestoreTests.BaseSource),
            [assets.CoreLib], "EntryPoint", "Run", [], Target: target, EmitStackTrace: stackTrace,
            Optimization: FinalWasmOptimization.O0)
        {
            IntermediateOutputPath = Name,
            CompiledUnits = true,
        };
        var services = new ServiceCollection().AddNetWasmCompiler();
        services.UseUnitMemory(memory);
        using var provider = services.BuildServiceProvider();
        NetWasmCompiler.Compile(provider, options);

        using var lease = provider.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var methods = provider.GetRequiredService<IMethodRepositoryFactory>().Create(lease.Snapshot);
        var fields = provider.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot);
        using var store = new MemoryUnitStoreLoader(memory).Load(Name);
        var kept = new Dictionary<UnitQueryKind, int>();
        var bare = new Dictionary<UnitQueryKind, int>();
        foreach (var segment in store.Segments)
        {
            if (segment is null) continue;
            for (var id = 0; id < segment.QueryCount; id++)
            {
                var query = segment.Query(id);
                if (query.Value.IsEmpty)
                {
                    bare[query.Kind] = bare.GetValueOrDefault(query.Kind) + 1;
                    continue;
                }
                kept[query.Kind] = kept.GetValueOrDefault(query.Kind) + 1;
                var key = query.Key.ToString();
                var value = UnitAnswerCodec.Decode(query.Kind, key, query.Value, methods, fields);
                var again = WholeUnitAnswers.Encode(query.Kind, key, value);
                Assert.True(again is not null && query.Value.SequenceEqual(again), $"{query.Kind} '{query.Key.ToString()}' reads back differently");
            }
        }
        Assert.True(kept.Count > 10, "too few kinds kept values: " + string.Join(", ", kept.Keys));
        // The whole-program plans are kept once per compile, beside its module; every function loaded asks whether it is a callback.
        Assert.Equal([UnitQueryKind.TargetPlans, UnitQueryKind.NativeCallback], bare.Keys.Order());
    }
}

// A compile keeps its whole-program plans beside its module; read back, they must be the
// plans the compile emitted against.
public sealed class UnitPlanCodecTests
{
    // JavaScript imports and exports, an asynchronous import, a callback and a delegate bound
    // to an import, which the plans keep beside the program's own.
    private const string Interop = """
        using System;
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;

        public static partial class EntryPoint
        {
            public static int Run(int input)
            {
                Func<string, string?> resolve = Host.Resolve;
                using var subscription = Host.Register(value => value * 2);
                Task<int> pending = Host.FetchAsync();
                Task waiting = Host.WaitAsync();
                ValueTask<int> ping = Host.PingAsync();
                return (resolve("x") ?? "").Length + pending.Id + waiting.Id + (ping.IsCompleted ? 1 : 0) +
                    Host.Day(DateTime.UnixEpoch);
            }

            [JSExport]
            public static int Twice(int value) => value * 2;
        }

        internal static class Host
        {
            [JSImport("resolve", "repro.host")]
            internal static extern string? Resolve(string name);

            [JSImport("register", "repro.host")]
            internal static extern JSSubscription Register(Func<int, int> callback);

            [JSImport("fetch", "repro.host")]
            internal static extern Task<int> FetchAsync();

            [JSImport("wait", "repro.host")]
            internal static extern Task WaitAsync();

            [JSImport("ping", "repro.host")]
            internal static extern ValueTask<int> PingAsync();

            [JSImport("day", "repro.host")]
            internal static extern int Day(DateTime value);
        }

        """;

    // An expression tree compiles to delegates over object arrays and reflected members.
    private const string Expressions = """
        using System;
        using System.Linq.Expressions;

        public class Box
        {
            public int Value;
            public virtual int Twice() => Value * 2;
        }

        public sealed class Doubled : Box
        {
            public override int Twice() => Value * 4;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Expression<Func<Box, int>> read = box => box.Value + box.Twice();
                return read.Compile()(input > 0 ? new Doubled { Value = input } : new Box { Value = input });
            }
        }
        """;

    // Delegates converted from other delegates bind their Invoke, by definition and, for a
    // generic delegate, by canonical name (issue 223).
    private const string PlansName = "plans";
    private const string PlansAssembly = "UnitPlans";

    private const string Delegates = """
        using System;

        public delegate int Transform(int value);

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Func<int, int> twice = value => value * 2;
                var transform = new Transform(twice);
                var back = new Func<int, int>(transform);
                Shape shape = input > 9 ? new Square() : new Circle();
                return back(Same(input)) + shape.Sides() + Listed(shape) + Marked(shape.GetType());
            }

            private static T Same<T>(T value) => value;

            private static int Listed(object item) => item is System.Collections.Generic.IEnumerable<object> or System.Collections.Generic.IComparer<string> ? 1 : 0;

            private static int Marked(Type type) => type.IsDefined(typeof(ObsoleteAttribute), false) || type.IsDefined(typeof(CLSCompliantAttribute), false) ? 1 : 0;

            private abstract class Shape { public abstract int Sides(); }
            private sealed class Square : Shape { public override int Sides() => 4; }
            private sealed class Circle : Shape { public override int Sides() => 0; }
        }
        """;

    // A program whose failed checks trap keeps no units, so its plans, which have no failure function, have no form.
    [Fact]
    public void PlansWithoutAnInitializationFailureAreNotKept()
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, "base");
        var (_, decoded, _) = Plans(assets, assembly, entry, WasmTarget.Wasm32, platformWorld: false);
        var target = decoded!.Target with
        {
            ModuleData = decoded.Target.ModuleData with { StaticInitializerFunctions = new([], null) },
        };

        Assert.Throws<InvalidOperationException>(() => Encoded(target, decoded.RuntimeObjects, decoded.Program, decoded.Layouts, decoded.Numbers));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, "base")]
    [InlineData(WasmTarget.Wasm64, "base")]
    [InlineData(WasmTarget.Wasm32, "kinds")]
    [InlineData(WasmTarget.Wasm32, "interop")]
    [InlineData(WasmTarget.Wasm64, "handles")]
    [InlineData(WasmTarget.Wasm32, "expressions")]
    [InlineData(WasmTarget.Wasm64, "delegates")]
    public void KeptPlansReadBackAsTheCompileUsedThem(WasmTarget target, string program)
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, program);
        // The expression program reaches a WASI 0.3 platform import, which needs the platform world an SDK build has.
        var (kept, decoded, used) = Plans(assets, assembly, entry, target, platformWorld: program == "expressions");

        Assert.NotNull(decoded);
        Assert.Equal(kept, Encoded(decoded.Target, decoded.RuntimeObjects, decoded.Program, decoded.Layouts, decoded.Numbers));
        Assert.Empty(decoded.Program.PatchableInstances);
        Assert.Empty(decoded.Program.CallableMethods);
        Assert.Null(decoded.Program.ReadMethods);
        Assert.Empty(decoded.Program.TypeCases);
        Assert.Empty(decoded.Program.VariantInterfaces);
        Assert.Empty(decoded.Program.AskedAttributes);
        Assert.Empty(decoded.Program.AskedMembers);
        Assert.NotEmpty(decoded.Program.AllocatedTypes);
        Assert.NotEmpty(decoded.Program.DirectMethods);
        var plans = decoded.Target;
        Assert.Equal(UnitTargetFingerprint.Of(used), UnitTargetFingerprint.Of(plans));
        var (expected, actual) = (used.FunctionIndices, plans.FunctionIndices);
        Assert.Equal(expected.DirectMethods.OrderBy(pair => pair.Key.ToString()), actual.DirectMethods.OrderBy(pair => pair.Key.ToString()));
        Assert.Equal(expected.ConstructedMethods.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            actual.ConstructedMethods.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        Assert.Equal(expected.DelegateInvokeHelpers.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            actual.DelegateInvokeHelpers.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        Assert.Equal(expected.DelegateMulticastHelpers.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            actual.DelegateMulticastHelpers.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        Assert.Equal(expected.ImportedMethods.OrderBy(pair => pair.Key.ToString()), actual.ImportedMethods.OrderBy(pair => pair.Key.ToString()));
        Assert.Equal(expected.JSImportForwarders.OrderBy(pair => pair.Key.ToString()), actual.JSImportForwarders.OrderBy(pair => pair.Key.ToString()));
        Assert.Equal(expected.DelegateInvokeMethods.OrderBy(pair => pair.Key.ToString()),
            actual.DelegateInvokeMethods.OrderBy(pair => pair.Key.ToString()));
        Assert.Equal(expected.ConstructedDelegateInvokeMethods.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            actual.ConstructedDelegateInvokeMethods.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        if (program == "delegates")
        {
            Assert.NotEmpty(actual.DelegateInvokeMethods);
            Assert.NotEmpty(actual.ConstructedDelegateInvokeMethods);
        }
        Assert.Equal(expected.ManagedThrowFunctionIndex, actual.ManagedThrowFunctionIndex);
        Assert.Equal(expected.ManagedRethrowFunctionIndex, actual.ManagedRethrowFunctionIndex);
        Assert.Equal(expected.FirstRuledOutThrow, actual.FirstRuledOutThrow);
        Assert.Equal(used.ModuleData.StaticDataEnd, plans.ModuleData.StaticDataEnd);
    }

    // A program without a runtime allocates with functions of its library, and lists what its arrays hold. Each part is kept and names the units.
    [Fact]
    public void PlansKeepWhatAModuleWithoutARuntimeAllocatesWith()
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, "base");
        var options = PlanOptions(assets, assembly, entry, WasmTarget.Wasm32, platformWorld: false);
        var (_, decoded, _) = Plans(options);
        ProgramNumber[] type = [new(ProgramNumberKind.Type, 5), new(ProgramNumberKind.Type, 6)];
        InstructionModuleTarget With(bool ofObjects, bool ofArrays, params ArrayStoreRuns[] stores) => decoded!.Target with
        {
            // The fingerprint is kept for a map.
            FunctionIndices = decoded.Target.FunctionIndices with { },
            LibraryAllocations = new(ofObjects ? OptionalFunctionIndex.At(3) : OptionalFunctionIndex.Missing, ofArrays ? OptionalFunctionIndex.At(4) : OptionalFunctionIndex.Missing),
            ArrayStores = [.. stores],
        };
        InstructionModuleTarget[] targets =
        [
            With(false, false), With(true, false), With(false, true),
            With(true, true, new ArrayStoreRuns(type[0], [new(type[1], type[1], true)])),
            With(true, true, new ArrayStoreRuns(type[0], [new(type[0], type[1], false)])),
            With(true, true, new ArrayStoreRuns(type[1], [new(type[0], type[1], false)]), new ArrayStoreRuns(type[0], [])),
        ];

        Assert.Equal(targets.Length, targets.Select(UnitTargetFingerprint.Of).Distinct().Count());
        foreach (var target in targets)
        {
            var bytes = Encoded(target, decoded!.RuntimeObjects, decoded.Program, decoded.Layouts, decoded.Numbers);
            var read = ReadBack(options, bytes);
            Assert.Equal(target.LibraryAllocations, read.LibraryAllocations);
            Assert.Equal(target.ArrayStores.Select(Text), read.ArrayStores.Select(Text));
        }
        static string Text(ArrayStoreRuns stores) => $"{stores.ElementTypeId}: {string.Join(' ', stores.Stored)}";
    }

    // What an edit of a running program needs to know of it: the instances of the methods it may change, and the methods its delegates may call.
    [Fact]
    public void AProgramThatTakesEditsKeepsItsMethodsAndCallables()
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, "delegates");
        var (kept, decoded, _) = Plans(PlanOptions(assets, assembly, entry, WasmTarget.Wasm32, platformWorld: false) with { HotReloadAssemblies = [PlansAssembly] });

        Assert.NotNull(decoded);
        Assert.Equal(kept, Encoded(decoded.Target, decoded.RuntimeObjects, decoded.Program, decoded.Layouts, decoded.Numbers));
        Assert.NotEmpty(decoded.Program.PatchableInstances);
        Assert.NotEmpty(decoded.Program.CallableMethods);
        Assert.NotNull(decoded.Program.ReadMethods);
        Assert.DoesNotContain(decoded.Program.ReadMethods, decoded.Program.DirectMethods.ContainsKey);
        Assert.Contains(decoded.Program.TypeCases, static cases => cases.Declaration is not null);
        var held = decoded.Program.VariantInterfaces.Select(static type => type.CanonicalName).ToArray();
        Assert.True(held.Length > 1);
        Assert.Equal(held.Order(StringComparer.Ordinal), held);
        Assert.All(held, type => Assert.True(decoded.Numbers.Types.ContainsKey(type), type));
        var asked = decoded.Program.AskedAttributes.Select(static type => type.CanonicalName).ToArray();
        Assert.True(asked.Length > 1);
        Assert.Equal(asked.Order(StringComparer.Ordinal), asked);
    }

    // A member that was not found may come with an edit.
    [Fact]
    public void AProgramThatTakesEditsKeepsWhatItLooksUp()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileUnsafeSource(PlansAssembly, """
            public static class EntryPoint
            {
                public static int Size => 4;
                public static int Run(int value) =>
                    (typeof(EntryPoint).GetProperty("Size") is null ? 0 : 1) + (typeof(EntryPoint).GetField("Missing") is null ? 0 : 2) + (typeof(EntryPoint).GetField("Another") is null ? 0 : 4);
            }
            """);
        var options = PlanOptions(assets, assembly, "EntryPoint", WasmTarget.Wasm32, platformWorld: false);
        var (kept, decoded, _) = Plans(options with { HotReloadAssemblies = [PlansAssembly] });

        Assert.NotNull(decoded);
        Assert.Equal(kept, Encoded(decoded.Target, decoded.RuntimeObjects, decoded.Program, decoded.Layouts, decoded.Numbers));
        var asked = decoded.Program.AskedMembers;
        Assert.Equal([new(MemberLookupKind.Property, "Size"), new(MemberLookupKind.Field, "Another"), new(MemberLookupKind.Field, "Missing")],
            asked.Where(static member => member.Name is "Size" or "Missing" or "Another"));
        Assert.Equal(asked.OrderBy(static member => member.Kind).ThenBy(static member => member.Name, StringComparer.Ordinal), asked);
        Assert.Empty(Plans(options).Decoded!.Program.AskedMembers);
    }

    // A method that lists types has cases of no declaration.
    [Fact]
    public void AProgramThatTakesEditsKeepsTheMethodsThatListTypes()
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, "kinds");
        var (kept, decoded, _) = Plans(PlanOptions(assets, assembly, entry, WasmTarget.Wasm32, platformWorld: false) with { HotReloadAssemblies = [PlansAssembly] });

        Assert.Equal(kept, Encoded(decoded!.Target, decoded.RuntimeObjects, decoded.Program, decoded.Layouts, decoded.Numbers));
        Assert.All(decoded.Program.TypeCases.Where(static cases => cases.Declaration is null), static cases => Assert.NotEmpty(cases.Methods));
        Assert.Contains(decoded.Program.TypeCases, static cases => cases is { Declaration: null, Reason: UnitTypeCaseReason.UninitializedObjects });
        // It puts values of more than one enum into text, and each case names its own.
        var named = decoded.Program.TypeCases.Where(static cases => cases.Reason == UnitTypeCaseReason.NamedEnumText).ToArray();
        Assert.True(named.Length > 1);
        Assert.Distinct(named.Select(static cases => cases.Enum!.Value));
        Assert.All(decoded.Program.TypeCases.Except(named), static cases => Assert.Null(cases.Enum));
    }

    // Relaxed SIMD changes the code of the methods it reaches: units compiled without it are not reused with it, and the
    // kept plans remember which they were.
    [Fact]
    public void RelaxedSimdKeepsItsOwnUnits()
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, "base");
        var options = PlanOptions(assets, assembly, entry, WasmTarget.Wasm32, platformWorld: false);

        var (_, plain, plainTarget) = Plans(options);
        var (_, relaxed, relaxedTarget) = Plans(options with { OptimizationOverrides = new(RelaxedSimd: true) });

        Assert.False(plain!.Target.RelaxedSimd);
        Assert.True(relaxed!.Target.RelaxedSimd);
        Assert.NotEqual(UnitTargetFingerprint.Of(plainTarget), UnitTargetFingerprint.Of(relaxedTarget));
        Assert.Equal(UnitTargetFingerprint.Of(relaxedTarget), UnitTargetFingerprint.Of(relaxed.Target));
    }

    // Each level keeps other locals off the stack across a later call, which the code of the methods follows.
    [Theory]
    [InlineData(ScalarCallPreservationPolicy.Disabled)]
    [InlineData(ScalarCallPreservationPolicy.FloatingPoint)]
    [InlineData(ScalarCallPreservationPolicy.Conservative)]
    public void PlansKeepWhichLocalsStayOffTheStackAcrossACall(ScalarCallPreservationPolicy policy)
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, "base");
        var options = PlanOptions(assets, assembly, entry, WasmTarget.Wasm32, platformWorld: false);
        var (_, kept, used) = Plans(options);
        var target = used with { ScalarCallPreservation = policy, FunctionIndices = used.FunctionIndices with { } };

        var read = ReadBack(options, Encoded(target, kept!.RuntimeObjects, kept.Program, kept.Layouts, kept.Numbers));

        Assert.Equal(policy, read.ScalarCallPreservation);
        Assert.Equal(UnitTargetFingerprint.Of(target), UnitTargetFingerprint.Of(read));
    }

    // What the runtime is asked for is in the code of the methods, so units are only reused with the same choices.
    [Fact]
    public void EveryRuntimeChoiceKeepsItsOwnUnits()
    {
        using var assets = TestAssets.Create();
        var (assembly, entry) = Program(assets, "base");
        var (_, _, target) = Plans(PlanOptions(assets, assembly, entry, WasmTarget.Wasm32, platformWorld: false));

        var choices = typeof(RuntimeImportSelection).GetProperties().Where(static choice => choice.PropertyType == typeof(bool) && choice.CanWrite).ToArray();
        Assert.NotEmpty(choices);
        Assert.All(choices, choice =>
        {
            object selection = target.RuntimeImportSelection;
            choice.SetValue(selection, !(bool)choice.GetValue(selection)!);
            // A fingerprint is worked out once for each map of functions.
            var other = target with { RuntimeImportSelection = (RuntimeImportSelection)selection, FunctionIndices = target.FunctionIndices with { } };
            Assert.NotEqual(UnitTargetFingerprint.Of(target), UnitTargetFingerprint.Of(other));
        });
    }

    // A program's native imports and callbacks are kept with its plans, so an edit beside them is still served.
    [Theory]
    [InlineData("[DllImport(\"native_math\", EntryPoint = \"add\")] private static extern int Add(int a, int b);")]
    [InlineData("[DllImport(\"host_ui\", EntryPoint = \"add\"), WasmImportLinkage] private static extern int Add(int a, int b);")]
    [InlineData("[UnmanagedCallersOnly(EntryPoint = \"add\", CallConvs = [typeof(CallConvCdecl)])] " +
        "private static int Add(int a, int b) => a + b;")]
    public void PlansKeepNativeImportsAndCallbacks(string native)
    {
        using var assets = TestAssets.Create();
        var callback = native.Contains("UnmanagedCallersOnly", StringComparison.Ordinal);
        var assembly = assets.CompileOptimizedUnsafeSource("UnitPlans", $$"""
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            public static unsafe class EntryPoint
            {
                {{native}}

                public static int Run(int input) =>
                    {{(callback ? "(delegate* unmanaged[Cdecl]<int, int, int>)&Add == null ? 0 : input" : "Add(input, 2)")}};
            }
            """);

        var (kept, decoded, used) = Plans(assets, assembly, "EntryPoint", WasmTarget.Wasm32);

        Assert.False(callback ? used.Plans.NativeCallbacks.Methods.IsEmpty : used.Plans.NativeImports.Methods.IsEmpty);
        AssertNativePlans(kept, decoded, used);
    }

    // Issue 226: an unmanaged calli's trampoline is a native import too, and the target names it.
    [Fact]
    public void PlansKeepTheTrampolinesOfUnmanagedCalls()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("UnitPlans", """
            public static unsafe class EntryPoint
            {
                public static int Run(int input) =>
                    input == 0 ? 0 : ((delegate* unmanaged<int, int>)(nint)input)(input);
            }
            """);

        var (kept, decoded, used) = Plans(assets, assembly, "EntryPoint", WasmTarget.Wasm32);

        Assert.Equal("netwasm_calli_ii", Assert.Single(used.Plans.NativeImports.CallSites.Trampolines).Symbol);
        AssertNativePlans(kept, decoded, used);
        Assert.Same(decoded!.Target.Plans.NativeImports.CallSites.Trampolines[0],
            Assert.Single(decoded.Target.Plans.NativeImports.CallSites.BySignature.Values).Trampoline);
    }

    // A trampoline whose pointer may be a managed delegate's asks for the delegate first.
    [Fact]
    public void PlansKeepATrampolinesWayToADelegate()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("UnitPlans", """
            using System.Runtime.InteropServices;

            public delegate int Change(int value);

            public static unsafe class EntryPoint
            {
                public static int Run(int input)
                {
                    Change change = value => value + 1;
                    return ((delegate* unmanaged<int, int>)Marshal.GetFunctionPointerForDelegate(change))(input);
                }
            }
            """);

        var (kept, decoded, used) = Plans(assets, assembly, "EntryPoint", WasmTarget.Wasm32);

        var finder = Assert.Single(used.Plans.NativeImports.CallSites.Trampolines).DelegateStubFinder;
        Assert.NotNull(finder);
        AssertNativePlans(kept, decoded, used);
        Assert.Equal(finder, Assert.Single(decoded!.Target.Plans.NativeImports.CallSites.Trampolines).DelegateStubFinder);
    }

    // A struct the C ABI passes and returns through memory, one it passes as its only field, and a callback only its
    // name reaches.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void PlansKeepEachWayTheNativeAbiPassesAValue(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("UnitPlans", """
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            public struct Pair { public long First; public double Second; }
            public struct Handle { public int Value; }

            public static unsafe class EntryPoint
            {
                [DllImport("native_math")] private static extern Pair Swap(Pair value, Handle handle, void* context);
                [DllImport("native_math")] private static extern void Close(Handle handle);

                [UnmanagedCallersOnly(EntryPoint = "named", CallConvs = [typeof(CallConvCdecl)])]
                private static Pair Named(Pair value) => value;

                [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
                private static void Addressed(Handle handle) { }

                public static int Run(int input)
                {
                    Close(new Handle { Value = input });
                    delegate* unmanaged[Cdecl]<Handle, void> addressed = &Addressed;
                    return (int)Swap(new Pair { First = input }, default, addressed).First;
                }
            }
            """);

        var (kept, decoded, used) = Plans(assets, assembly, "EntryPoint", target);

        Assert.Equal(2, used.Plans.NativeImports.Methods.Length);
        Assert.Contains(used.Plans.NativeImports.Methods, import => import.Abi.Lowering.HiddenResultParameterIndex is not null);
        Assert.Contains(used.Plans.NativeCallbacks.Methods, callback => callback.IsAddressTaken);
        Assert.Contains(used.Plans.NativeCallbacks.Methods, callback => !callback.IsAddressTaken);
        // The plans name the methods that native code calls and those the program calls in it.
        Assert.NotEmpty(decoded!.NamedDefinitions);
        AssertNativePlans(kept, decoded, used);
    }

    // The plans read back are the ones the compile emitted against, and are written the same again.
    private static void AssertNativePlans(byte[] kept, UnitPlans? decoded, InstructionModuleTarget used)
    {
        Assert.NotNull(decoded);
        Assert.Equal(kept, Encoded(decoded.Target, decoded.RuntimeObjects, decoded.Program, decoded.Layouts, decoded.Numbers));
        Assert.Equal(UnitTargetFingerprint.Of(used), UnitTargetFingerprint.Of(decoded.Target));
        Assert.Equal(used.Plans.NativeCallbacks.Methods.Select(callback => callback.GetterIndex),
            decoded.Target.Plans.NativeCallbacks.Methods.Select(callback => callback.GetterIndex));
    }

    [Theory]
    [InlineData("short")]
    [InlineData("magic")]
    [InlineData("version")]
    [InlineData("trailing")]
    public void DamagedPlansAreNotRead(string damage)
    {
        using var assets = TestAssets.Create();
        var (kept, _, _) = Plans(assets, assets.CompileOptimizedSource("UnitPlans", CompiledUnitRestoreTests.BaseSource),
            "EntryPoint", WasmTarget.Wasm32);
        var bytes = damage switch
        {
            "short" => kept[..7],
            "magic" => [(byte)(kept[0] ^ 1), .. kept[1..]],
            "version" => [.. kept[..4], (byte)(kept[4] + 1), .. kept[5..]],
            _ => [.. kept, 0],
        };

        var read = () => UnitPlanCodec.Decode([bytes], new UnreadMethods(), new UnreadFields());

        if (damage == "trailing")
            Assert.Throws<InvalidDataException>(() => read());
        else
            Assert.Null(read());
    }

    private static (string Assembly, string Entry) Program(TestAssets assets, string program) => program switch
    {
        "base" => (assets.CompileOptimizedSource("UnitPlans", CompiledUnitRestoreTests.BaseSource), "EntryPoint"),
        "kinds" => (assets.CompileOptimizedUnsafeSource("UnitPlans", UnitQueryKindTests.Source), "EntryPoint"),
        "interop" => (assets.CompileOptimizedSource("UnitPlans", Interop), "EntryPoint"),
        "expressions" => (assets.CompileOptimizedSource("UnitPlans", Expressions), "EntryPoint"),
        "delegates" => (assets.CompileOptimizedSource("UnitPlans", Delegates), "EntryPoint"),
        _ => (Handles(assets), "MemberHandles.EntryPoint"),
    };

    private static string Handles(TestAssets assets)
    {
        var path = Path.Combine(assets.Directory, "MemberHandles.dll");
        File.WriteAllBytes(path, [.. new Correctness.MemberHandleFixtureBuilder().Build()]);
        return path;
    }

    // The plans a compile kept, read back, and the target it emitted against.
    private static (byte[] Kept, UnitPlans? Decoded, InstructionModuleTarget Used) Plans(TestAssets assets, string assembly,
        string entry, WasmTarget target, bool platformWorld = false) =>
        Plans(PlanOptions(assets, assembly, entry, target, platformWorld));

    private static CompilerOptions PlanOptions(TestAssets assets, string assembly, string entry, WasmTarget target, bool platformWorld) =>
        new(assembly, [assets.CoreLib], entry, "Run", [], Target: target,
            WitPath: platformWorld ? Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0") : null,
            WitWorld: platformWorld ? "netwasm:platform/platform@1.0.0" : null,
            Optimization: FinalWasmOptimization.O0,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"))
        {
            IntermediateOutputPath = PlansName,
            CompiledUnits = true,
        };

    private static (byte[] Kept, UnitPlans? Decoded, InstructionModuleTarget Used) Plans(CompilerOptions options)
    {
        var memory = new UnitStoreMemory();
        var services = new ServiceCollection().AddNetWasmCompiler();
        services.UseUnitMemory(memory);
        CapturingUnitStates? captured = null;
        services.Replace(ServiceDescriptor.Singleton<ICompiledUnitStateFactory>(provider =>
            captured = new(ActivatorUtilities.CreateInstance<CompiledUnitStateFactory>(provider))));
        using var provider = services.BuildServiceProvider();
        NetWasmCompiler.Compile(provider, options);
        var used = captured?.Last?.Target;
        Assert.NotNull(used);

        var kept = memory.Kept(PlansName);
        Assert.NotNull(kept);
        using var lease = provider.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath,
            options.ReferencePaths, options.ReferenceAssemblyAliases);
        var methods = provider.GetRequiredService<IMethodRepositoryFactory>().Create(lease.Snapshot);
        var fields = provider.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot);
        // Those a caller has already are taken.
        var numbers = new NetWasm.Compiler.Core.Numbering.ProgramNumbers();
        Assert.Same(numbers, UnitPlanCodec.Decode(kept.Plans, methods, fields, numbers)!.Numbers);
        return (Joined(kept.Plans), new KeptPlanReader(new RecordingDefinitionsFactory()).Read(kept, null!, methods, fields), used);
    }

    private static InstructionModuleTarget ReadBack(CompilerOptions options, byte[] plans)
    {
        using var provider = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var lease = provider.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths, options.ReferenceAssemblyAliases);
        return UnitPlanCodec.Decode([plans], provider.GetRequiredService<IMethodRepositoryFactory>().Create(lease.Snapshot),
            provider.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot))!.Target;
    }

    private static byte[] Encoded(InstructionModuleTarget target, NetWasm.Compiler.Core.IRuntimeObjectLayout runtimeObjects, UnitProgramFacts program, UnitKeptLayouts layouts,
        NetWasm.Compiler.Core.Numbering.ProgramNumbers numbers) => Joined(UnitPlanCodec.Encode(target, runtimeObjects, program, layouts, numbers, new UnitPlanMemoryPolicy()));

    private static byte[] Joined(ImmutableArray<ReadOnlyMemory<byte>> pieces) => [.. pieces.SelectMany(static piece => piece.ToArray())];

    private sealed class UnreadMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new InvalidOperationException("not read");
    }

    private sealed class UnreadFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException("not read");
    }

    private sealed class CapturingUnitStates(ICompiledUnitStateFactory inner) : ICompiledUnitStateFactory
    {
        public CompiledUnitState? Last { get; private set; }

        public CompiledUnitState? Create(CompilerOptions options, MetadataCompilationSnapshot metadata,
            CompilationInputObservation? inputs, ReachableProgram program,
            NetWasm.Compiler.ComponentModel.Optimization.BranchPrefixDuplicationPolicy branchPrefixDuplication,
            NetWasm.Compiler.ComponentModel.Optimization.DispatcherEliminationPolicy dispatcherElimination,
            NetWasm.Compiler.Wasm.Units.UnitKeptCompile? servedFrom) =>
            Last = inner.Create(options, metadata, inputs, program, branchPrefixDuplication, dispatcherElimination,
                servedFrom);
    }
}
