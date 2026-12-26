// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// An object reached only through locals for its fields becomes a local per
// field once its constructor and calls are inlined: foreach's enumerator over
// an array seen as an interface, also anew on each round of an outer loop, a
// class allocated in a loop, copied and tested for null, and fields written
// in a handler, and an object a compound assignment holds only on the stack.
// An object passed to a call, a finalizable one, a type whose static
// constructor construction must run, and an older object a filtered handler
// reads after a newer one of its type keep their allocations.
public sealed partial class AllocationScalarReplacementCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private sealed class Point
            {
                public int X;
                public long Y;
                public double Z;
                public string? Name;

                public Point(int x, long y)
                {
                    X = x;
                    Y = y;
                }
            }

            private sealed class Small
            {
                public byte B;
                public Small(byte b) { B = b; }
            }

            private sealed class Finalized
            {
                public int Value;
                public Finalized(int value) { Value = value; }
                ~Finalized() { }
            }

            // Without beforefieldinit, constructing an instance runs the static constructor.
            private sealed class Counted
            {
                static Counted() { Initialized++; }
                public int Value;
                public Counted(int value) { Value = value; }
            }

            private static int Initialized;
            private static int[]? Values;

            private static IEnumerable<int> Sequence() => Values!;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ViaInterface(int input)
            {
                IEnumerable<int> values = Values!;
                var sum = input;
                foreach (var value in values) sum = sum * 31 + value;
                return sum;
            }

            // A new enumerator on every round of the outer loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ViaInterfaceInLoop()
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    IEnumerable<int> values = Sequence();
                    foreach (var value in values) sum ^= (value + round) << 3;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Points(int input)
            {
                long total = 0;
                for (var i = 0; i < 20; i++)
                {
                    var point = new Point(input + i, i * 1000L);
                    point.Z = point.X * 0.5;
                    var suffix = i % 3 == 0 ? "ab" : "";
                    if (point.Name == null) point.Name = "n" + suffix;
                    Point? other = point;
                    if (other != null) total += point.X + point.Y + (long)point.Z + point.Name.Length;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Guarded(int input)
            {
                var point = new Point(input, 1);
                try
                {
                    point.X = checked(point.X * 1_000_000);
                }
                catch (OverflowException)
                {
                    point.X = -1;
                }
                return point.X;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Point point) => point.X;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Escapes(int input)
            {
                var point = new Point(input, 3);
                point.X += 2;
                return Read(point) + (int)point.Y;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Narrow(int input)
            {
                var small = new Small(unchecked((byte)input));
                small.B += 200;
                return small.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Final(int input)
            {
                var finalized = new Finalized(input);
                finalized.Value *= 3;
                return finalized.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Precise(int input)
            {
                var before = Initialized;
                var counted = new Counted(input);
                return before * 1000 + Initialized * 100 + counted.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fail(int value)
            {
                if (value >= 0) throw new InvalidOperationException();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Filtered(int input)
            {
                var older = new Point(input, 1);
                try
                {
                    var newer = new Point(input * 2, 2);
                    if (input > 3) newer.X = newer.X + 1;
                    Fail(newer.X);
                    return newer.X;
                }
                catch (InvalidOperationException) when (input >= 0)
                {
                    return older.X;
                }
            }

            public static int Run(int input)
            {
                Values = [input, input * 2, input * 3, 7];
                return ViaInterface(input) + ViaInterfaceInLoop() * 19 + (int)(Points(input) % 1_000_003) * 3 +
                    Guarded(input) * 5 + Escapes(input) * 7 + Narrow(input) * 11 + Final(input) * 13 + Precise(input) * 17 + Filtered(input) * 23;
            }
        }
        """;

    // The methods whose allocations the pass replaces; without it, each allocates.
    private static readonly string[] Replaceable = ["ViaInterface", "ViaInterfaceInLoop", "Points", "Guarded", "Narrow"];

    // As desktop .NET computes them, each input in a new process.
    public static TheoryData<int, int> Cases => new()
    {
        { 0, 575644 },
        { 1, 6530550 },
        { 2, 12487888 },
        { 5, 30352606 },
        { 40, 238796204 },
        { 5000, 483666791 },
    };

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void O3ReplacesOnlyNonEscapingAllocations(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"AllocationScalarReplacement_{target}", Source);

        var replaced = Compile(assets, assembly, target, null);
        var kept = Compile(assets, assembly, target,
            new WasmOptimizationOverrides(AllocationScalarReplacement: ManagedAllocationScalarReplacement.Disabled));

        var allocating = Allocating(assets, replaced);
        Assert.Equal(["Escapes", "Filtered", "Final", "Precise"], allocating
            .Intersect([.. Replaceable, "Escapes", "Final", "Precise", "Filtered"]).Order());
        Assert.Empty(Replaceable.Except(Allocating(assets, kept)));
        foreach (var (input, expected) in Cases.Select(row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                replaced.ApplicationModule, assets.Directory, input, target, replaced.StaticDataEnd));
        }
        Assert.Equal(6530550, ExecuteWithStandardWasiNode(
            kept.ApplicationModule, assets.Directory, 1, target, kept.StaticDataEnd));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReplacedAllocationsMatchDesktopAtOz(int input, int expected)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("AllocationScalarReplacementOz", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.Oz));

        Assert.Equal(expected, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // do-while in a finally makes the handler's first instruction the loop's
    // head, so the handler starts from both its protected region and the loop.
    private const string LoopingFinallySource = """
        public static class EntryPoint
        {
            private sealed class Box
            {
                public int Value;
                public Box(int value) { Value = value; }
            }

            public static int Run(int input)
            {
                var box = new Box(input);
                var rounds = 0;
                try
                {
                    // Not +=, whose dup the pass declines.
                    box.Value = box.Value + 2;
                }
                finally
                {
                    do { rounds++; } while (rounds < 3);
                }
                return box.Value * 10 + rounds;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AHandlerThatLoopsToItsStartKeepsTheObjectsItsRegionHeld(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"AllocationLoopingFinally_{target}", LoopingFinallySource);
        var result = Compile(assets, assembly, target, null);

        // (input + 2) * 10 + 3.
        foreach (var (input, expected) in new[] { (1, 33), (5, 73) })
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Constructors that store what a static getter returns, as an iterator's stores the managed thread's id: a getter that
    // only returns a constant is the constant, one that does more is still called and its object stays.
    private const string GetterSource = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private static int Initialized;
            private static int Counter;

            private static long Wide => 1L << 40;
            private static double Half => 0.5;
            private static int Next => ++Counter;
            private static int Called { [MethodImpl(MethodImplOptions.NoInlining)] get => 6; }

            // Without beforefieldinit, calling the getter runs the static constructor.
            private static class Counted
            {
                static Counted() { Initialized++; }
                public static int Value => 5;
            }

            private class Threaded
            {
                public int State;
                public readonly int Thread;
                public Threaded(int state) { State = state; Thread = Environment.CurrentManagedThreadId; }
            }

            private sealed class Derived : Threaded
            {
                public long Wide;
                public double Half;
                public Derived(int state) : base(state) { Wide = EntryPoint.Wide; Half = EntryPoint.Half; }
            }

            private sealed class Holder
            {
                public int Value;
                public int Input;
                public Holder(int input, bool _) { Input = input; Value = Next; }
                public Holder(int input, int _) { Input = input; Value = Called; }
                public Holder(int input, long _) { Input = input; Value = Counted.Value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Thread(int input)
            {
                var threaded = new Threaded(input);
                threaded.State = threaded.State + 3;
                return threaded.State * 10 + threaded.Thread;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Chain(int input)
            {
                var total = 0;
                for (var i = 0; i < 4; i++)
                {
                    var derived = new Derived(input + i);
                    total += derived.State * derived.Thread + (int)(derived.Wide >> 38) + (int)(derived.Half * 8);
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Computed(int input)
            {
                var holder = new Holder(input, true);
                return holder.Input + holder.Value * 100 + Counter;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NotInlined(int input)
            {
                var holder = new Holder(input, 0);
                return holder.Input + holder.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Precise(int input)
            {
                var before = Initialized;
                var holder = new Holder(input, 0L);
                return before * 1000 + Initialized * 100 + holder.Input + holder.Value;
            }

            public static int Run(int input) =>
                Thread(input) + Chain(input) * 3 + Computed(input) * 5 + NotInlined(input) * 7 + Precise(input) * 11;
        }
        """;

    // As desktop .NET computes them, each input in a new process.
    public static TheoryData<int, int> GetterCases => new()
    {
        { 0, 1847 },
        { 1, 1892 },
        { 5, 2072 },
        { 40, 3647 },
        { -7, 1532 },
    };

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AConstructorThatStoresAConstantGettersValueDoesNotKeepTheObject(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"AllocationConstantGetter_{target}", GetterSource);

        var result = Compile(assets, assembly, target, null);

        Assert.Equal(["Computed", "NotInlined", "Precise"], Allocating(assets, result)
            .Intersect(["Thread", "Chain", "Computed", "NotInlined", "Precise"]).Order());
        foreach (var (input, expected) in GetterCases.Select(row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    [Theory]
    [MemberData(nameof(GetterCases))]
    public void ConstantGettersInConstructorsMatchDesktopAtOz(int input, int expected)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("AllocationConstantGetterOz", GetterSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.Oz));

        Assert.Equal(expected, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // Fields narrower than an int32 and struct fields, also used through their addresses by a method of the struct's own that
    // is called. A field's address that goes elsewhere, comes back from the struct's method, or is read as another type, and
    // fields that overlap, keep the object. A branch among an object's uses keeps it in a local.
    private const string FieldSource = """
        using System.Diagnostics.CodeAnalysis;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public static class EntryPoint
        {
            private struct Point
            {
                public int X;
                public long Y;
                public Point(int x, long y) { X = x; Y = y; }
                [MethodImpl(MethodImplOptions.NoInlining)]
                public void MoveCalled(int by) => X = X + by;
                [UnscopedRef]
                [MethodImpl(MethodImplOptions.NoInlining)]
                public ref int Self() => ref X;
            }

            private sealed class Flags
            {
                public byte Small;
                public bool Set;
                public short Signed;
                public Flags(byte small) { Small = small; Set = true; }
            }

            private sealed class Holder
            {
                public Point Point;
                public readonly Point Fixed;
                public Holder(Point value) { Fixed = value; }
            }

            [StructLayout(LayoutKind.Explicit)]
            private sealed class Overlapping
            {
                [FieldOffset(0)] public int Bits;
                [FieldOffset(0)] public float Number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Narrow(int input)
            {
                var flags = new Flags(unchecked((byte)input));
                flags.Small = unchecked((byte)(flags.Small + 200));
                flags.Signed = unchecked((short)(input * 1000));
                if (input > 1) flags.Set = false;
                return flags.Small + flags.Signed + (flags.Set ? 1 : 0);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Structs(int input)
            {
                long total = 0;
                for (var i = 0; i < 4; i++)
                {
                    var holder = new Holder(new Point(input, i));
                    total += holder.Point.X;
                    holder.Point = new Point(input + i, 5);
                    holder.Point.X = holder.Point.X + 3;
                    holder.Point.Y = holder.Point.X * 2L;
                    total = total * 3 + holder.Point.X + holder.Point.Y + holder.Fixed.X + holder.Fixed.Y;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Called(int input)
            {
                var holder = new Holder(default);
                holder.Point.X = input;
                if (input == 1) holder.Point.X = 5;
                holder.Point.MoveCalled(7);
                return holder.Point.X;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Add(ref Point point, int by) => point.X = point.X + by;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Passed(int input)
            {
                var holder = new Holder(default);
                if (input == 1) holder.Point.X = 5;
                Add(ref holder.Point, input);
                return holder.Point.X;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Returned(int input)
            {
                var scratch = 0;
                ref var kept = ref scratch;
                for (var round = 0; round < 2; round++)
                {
                    var holder = new Holder(default);
                    holder.Point.X = input + round;
                    if (round == 0) kept = ref holder.Point.Self();
                }
                return kept;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Reinterpreted(int input)
            {
                var holder = new Holder(default);
                if (input == 1) holder.Point.Y = 5;
                Unsafe.As<Point, int>(ref holder.Point) = input * 2;
                return holder.Point.X;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Overlaps(int input)
            {
                var both = new Overlapping();
                both.Number = input;
                if (input == 1) both.Bits = 5;
                both.Bits = both.Bits + 1;
                return both.Bits;
            }

            public static int Run(int input) =>
                Narrow(input) + (int)Structs(input) * 3 + Called(input) * 5 + Passed(input) * 11 +
                    Returned(input) * 13 + Reinterpreted(input) * 17 + Overlaps(input) * 19;
        }
        """;

    // As desktop .NET computes them.
    public static TheoryData<int, int> FieldCases => new() { { 0, 1551 }, { 1, 3265 }, { 3, -994043866 }, { 60, -296718610 }, { 70000, 1365886862 } };

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void O3SplitsNarrowAndStructFields(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"AllocationFieldSplitting_{target}", FieldSource);

        var replaced = Compile(assets, assembly, target, null);

        string[] kept = ["Overlaps", "Passed", "Reinterpreted", "Returned"];
        string[] split = ["Called", "Narrow", "Structs"];
        Assert.Equal(kept, Allocating(assets, replaced).Intersect([.. kept, .. split]).Order());
        Assert.Empty(split.Except(Allocating(assets, Compile(assets, assembly, target,
            new WasmOptimizationOverrides(AllocationScalarReplacement: ManagedAllocationScalarReplacement.Disabled)))));
        foreach (var (input, expected) in FieldCases.Select(row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                replaced.ApplicationModule, assets.Directory, input, target, replaced.StaticDataEnd));
        }
    }

    // The EntryPoint methods that call the runtime's object allocation.
    private static string[] Allocating(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        var allocate = AllocateImport().Matches(printed.StandardOutput).Select(static match => match.Groups[1].Value).ToArray();
        Assert.NotEmpty(allocate);
        return [.. FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ')], Body: function))
            .Where(function => function.Name.StartsWith("$EntryPoint::", StringComparison.Ordinal) &&
                allocate.Any(name => Regex.IsMatch(function.Body, $@"^\s*call {Regex.Escape(name)}\s*$", RegexOptions.Multiline)))
            .Select(static function => function.Name["$EntryPoint::".Length..])];
    }

    private static CompilationResult Compile(
        TestAssets assets,
        string assembly,
        WasmTarget target,
        WasmOptimizationOverrides? overrides) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: FinalWasmOptimization.O3, OptimizationOverrides: overrides));

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"\(import ""[^""]+"" ""(?:allocate|allocate_object|allocate_object_fallback|allocate_finalizable)"" \(func (\$\S+)")]
    private static partial Regex AllocateImport();
}
