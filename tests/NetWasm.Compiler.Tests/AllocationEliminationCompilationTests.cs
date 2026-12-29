// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class AllocationEliminationCompilationTests
{
    private const string Source = """
        public interface IShape
        {
            int Sides { get; }
        }
        public sealed class Square : IShape
        {
            public int Sides => 4;
        }
        public sealed class Point
        {
            private readonly int _x;
            private readonly int _y;
            public Point(int x, int y) { _x = x; _y = y; }
        }
        public sealed class Counted
        {
            public static int Made;
            public Counted() => Made++;
        }
        public sealed class Tracked
        {
            ~Tracked() { }
        }
        public static class EntryPoint
        {
            private static int _reads;
            private static int Next() => ++_reads;
            private static int Sides<T>() where T : IShape, new() => new T().Sides;
            public static int Run(int input)
            {
                var total = 0;
                for (var index = 0; index < input; index++)
                {
                    total += Sides<Square>();
                    // Unused objects; the arguments still run.
                    var point = new Point(Next(), index);
                    var counted = new Counted();
                    var tracked = new Tracked();
                }
                return total * 1000 + _reads * 10 + Counted.Made;
            }
        }
        """;

    [Theory]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void UnusedAllocationsDisappearWhileObservableOnesStay(bool optimize, WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("AllocationElimination", Source) : assets.CompileSource("AllocationElimination", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));
        var run = result.Program.Methods.Values.Single(body => body.Method.Definition.LoopTwinOf is null && body.Method.Definition.Name == "Run");
        var allocated = run.Body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.NewObject)
            .Select(static instruction => ((CilOperand.MethodInstance)instruction.Operand).Value.DeclaringType.FullName)
            .ToHashSet();

        // The constructor with an effect and the finalizable object always stay.
        Assert.Contains("Counted", allocated);
        Assert.Contains("Tracked", allocated);
        Assert.Equal(preset == FinalWasmOptimization.None, allocated.Contains("Point"));
        // At O3, and at Oz because the call is inside the loop, Sides<Square> inlines, so its Square goes as well.
        Assert.Equal(preset != FinalWasmOptimization.None, !allocated.Contains("Square") &&
            !result.Program.ConstructedMethods.Values.Any(static body => body.Method.Definition.Name == "Sides"));
        foreach (var input in new[] { 0, 3 })
        {
            Assert.Equal(input * 4 * 1000 + input * 10 + input,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Constructors that store what a static getter returns, as an iterator's stores the managed thread's id. Nothing reads the
    // objects, so they go where the getter only returns a constant; a getter that does more is still called.
    private const string GetterSource = """
        using System;
        using System.Runtime.CompilerServices;
        public class Threaded
        {
            private readonly int _state;
            private readonly int _thread;
            public Threaded(int state) { _state = state; _thread = Environment.CurrentManagedThreadId; }
        }
        public sealed class Derived : Threaded
        {
            private readonly bool _on;
            public Derived(int state) : base(state) => _on = EntryPoint.On;
        }
        public sealed class Numbered
        {
            private readonly int _number;
            public Numbered() => _number = EntryPoint.Next;
        }
        public sealed class Called
        {
            private readonly int _value;
            public Called() => _value = EntryPoint.Kept;
        }
        public sealed class Initializing
        {
            private readonly int _value;
            public Initializing() => _value = Counted.Value;
        }
        public static class Counted
        {
            // Without beforefieldinit, calling the getter runs it.
            static Counted() => EntryPoint.Initialized += 7;
            public static int Value => 5;
        }
        public static class EntryPoint
        {
            public static int Initialized;
            private static int _number;
            public static bool On => true;
            public static int Next => ++_number;
            public static int Kept { [MethodImpl(MethodImplOptions.NoInlining)] get => 6; }
            public static int Run(int input)
            {
                var total = 0;
                for (var index = 0; index < input; index++)
                {
                    _ = new Threaded(index);
                    _ = new Derived(index);
                    _ = new Numbered();
                    _ = new Called();
                    _ = new Initializing();
                    total += index;
                }
                return total * 1000 + _number * 100 + Initialized;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void AnUnusedObjectWhoseConstructorStoresAConstantGettersValueDisappears(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("AllocationEliminationGetters", GetterSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));
        var run = result.Program.Methods.Values.Single(body => body.Method.Definition.LoopTwinOf is null && body.Method.Definition.Name == "Run");

        Assert.Equal(["Called", "Initializing", "Numbered"], run.Body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.NewObject)
            .Select(static instruction => ((CilOperand.MethodInstance)instruction.Operand).Value.DeclaringType.FullName).Distinct().Order());
        // As desktop .NET computes them, each input in a new process.
        foreach (var (input, expected) in new[] { (0, 0), (1, 107), (6, 15607) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private const string DelegateSource = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private static int _calls;
            private static int Count() => ++_calls;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Call(Func<string, int> parse, int input) => parse(input.ToString());
            public static int Run(int input)
            {
                var unused = new Func<int>(Count);
                return Call(new Func<string, int>(int.Parse), input) + _calls;
            }
        }
        """;

    // The elimination drops a delegate that nothing uses, and none that something may.
    [Theory]
    [InlineData(ManagedAllocationElimination.Disabled, 2)]
    [InlineData(ManagedAllocationElimination.Enabled, 1)]
    public void AnUnusedDelegateDisappearsUnlessTheEliminationIsOff(ManagedAllocationElimination elimination, int made)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("AllocationEliminationDelegate", DelegateSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3, OptimizationOverrides: new(AllocationElimination: elimination)));
        var run = result.Program.Methods.Values.Single(static body => body.Method.Definition.Name == "Run");

        Assert.Equal(made, run.Body.Instructions.Count(static instruction => instruction.Operation == CilOperation.NewObject));
        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, WasmTarget.Wasm32, result.StaticDataEnd));
    }
}
