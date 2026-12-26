// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class ReadOnlySpanRvaCompilationTests
{
    private const string Source = """
        using System;

        public static class EntryPoint
        {
            private static ReadOnlySpan<byte> Bytes => [1, 2];
            private static ReadOnlySpan<sbyte> SBytes => [-1, 2];
            private static ReadOnlySpan<bool> Booleans => [false, true];
            private static ReadOnlySpan<char> Characters => ['a', 'z'];
            private static ReadOnlySpan<short> Int16s => [-3, 4];
            private static ReadOnlySpan<ushort> UInt16s => [5, 6];
            private static ReadOnlySpan<int> Int32s => [-7, 8];
            private static ReadOnlySpan<uint> UInt32s => [9, 10];
            private static ReadOnlySpan<long> Int64s => [-11, 12];
            private static ReadOnlySpan<ulong> UInt64s => [13, 14];
            private static ReadOnlySpan<float> Singles => [1.5f, 2.5f];
            private static ReadOnlySpan<double> Doubles => [3.5, 4.5];

            public static int Run(int input)
            {
                if (Bytes[1] != 2 || SBytes[0] != -1 || !Booleans[1] ||
                    Characters[1] != 'z' || Int16s[0] != -3 || UInt16s[1] != 6 ||
                    Int32s[0] != -7 || UInt32s[1] != 10 || Int64s[0] != -11 ||
                    UInt64s[1] != 14 || Singles[0] != 1.5f || Doubles[1] != 4.5)
                {
                    return 1;
                }
                return input + 1;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void CompilerMaterializesEverySupportedPrimitiveRvaSpan(
        WasmTarget target,
        bool optimize)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var observed = executor.Execute(new CompilationScenario(
            $"ReadOnlySpanRvaPrimitives_{target}_{optimize}",
            Source,
            "EntryPoint",
            Optimize: optimize,
            target,
            41,
            []));

        Assert.Equal(42, observed);
    }

    // Constant spans of enums: Roslyn reads them from data with RuntimeHelpers.CreateSpan<TEnum>, and an enum from
    // another assembly (CoreLib's DayOfWeek and StringComparison) comes as a type argument decoded from a reference.
    private const string EnumSource = """
        using System;

        public enum Local : short { First = -2, Second = 7 }

        public static class EntryPoint
        {
            private static ReadOnlySpan<DayOfWeek> Days => [DayOfWeek.Monday, DayOfWeek.Sunday, DayOfWeek.Friday];
            private static ReadOnlySpan<StringComparison> Modes => [StringComparison.Ordinal, StringComparison.CurrentCulture];
            private static ReadOnlySpan<Local> Locals => [Local.Second, Local.First];

            public static int Run(int input)
            {
                if (Days.Length != 3 || Days[2] != DayOfWeek.Friday || Days[1] != DayOfWeek.Sunday ||
                    Modes[0] != StringComparison.Ordinal || Modes[1] != StringComparison.CurrentCulture ||
                    Locals[0] != Local.Second || Locals[1] != Local.First)
                {
                    return 1;
                }
                return input + 1;
            }
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnumSpansFromAnyAssemblyReadTheirData(bool optimize)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var observed = executor.Execute(new CompilationScenario(
            $"ReadOnlySpanRvaEnums_{optimize}",
            EnumSource,
            "EntryPoint",
            Optimize: optimize,
            WasmTarget.Wasm32,
            41,
            []));

        Assert.Equal(42, observed);
        var assembly = assets.CompileOptimizedSource("ReadOnlySpanRvaEnumStructure", EnumSource);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            OptimizationOverrides: new(StaticDataViewElimination: ManagedStaticDataViewElimination.Disabled)));
        Assert.DoesNotContain(compilation.Program.Methods.Values
            .SelectMany(method => method.Body.Instructions), instruction =>
            instruction.Operation == CilOperation.Call &&
            instruction.Operand is CilOperand.MethodInstance method &&
            method.Value.Definition.Name == "CreateSpan");
    }

    [Fact]
    public void EveryPrimitiveGetterRetainsRvaDataWithoutCreateSpanCalls()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource(
            "ReadOnlySpanRvaStructure",
            Source);
        // Oz's static data-view elimination folds these constant reads away, so it stays off here;
        // StaticDataViewEliminatorTests covers it.
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            OptimizationOverrides: new(StaticDataViewElimination: ManagedStaticDataViewElimination.Disabled)));
        var creations = compilation.Program.Methods.Values
            .SelectMany(method => method.Body.Instructions)
            .Where(instruction =>
                instruction.Operation == CilOperation.CreateReadOnlySpanFromRva)
            .Select(instruction => Assert.IsType<CilOperand.ReadOnlySpanData>(
                instruction.Operand))
            .ToArray();

        // Roslyn uses the pointer constructor for byte-sized elements, which is the same view.
        Assert.Equal(
            ["primitive:bool", "primitive:char", "primitive:f4", "primitive:f8", "primitive:i1", "primitive:i2",
                "primitive:i4", "primitive:i8", "primitive:u1", "primitive:u2", "primitive:u4", "primitive:u8"],
            creations.Select(creation => creation.ElementType.CanonicalName).Order());
        Assert.All(creations, creation =>
        {
            Assert.True(creation.ElementCount > 0);
            Assert.Contains(
                creation.Field.Definition.Key,
                compilation.Program.Fields);
        });
        Assert.DoesNotContain(compilation.Program.Methods.Values
            .SelectMany(method => method.Body.Instructions), instruction =>
            instruction.Operation == CilOperation.Call &&
            instruction.Operand is CilOperand.MethodInstance method &&
            method.Value.Definition.Name == "CreateSpan");
    }

    [Fact]
    public void O3EliminatesNonescapingStaticDataViewBeforeLayout()
    {
        const string source = """
            using System;

            public static class EntryPoint
            {
                private static ReadOnlySpan<uint> Values => [10, 20];

                public static int Run(int input) => (int)Values[input];
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource(
            "ReadOnlySpanStaticDataElimination",
            source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            Optimization: FinalWasmOptimization.O3));
        var entry = compilation.Program.Methods.Values.Single(method =>
            method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Run");

        var load = Assert.Single(entry.Body.Instructions.Where(instruction =>
            instruction.Operation == CilOperation.LoadStaticDataElement));
        var data = Assert.IsType<CilOperand.ReadOnlySpanData>(load.Operand);
        Assert.Equal("primitive:u4", data.ElementType.CanonicalName);
        Assert.Equal(2, data.ElementCount);
        Assert.DoesNotContain(entry.Body.Instructions, instruction =>
            instruction.Operation is
                CilOperation.LoadLocalAddress or
                CilOperation.StoreLocal or
                CilOperation.CreateReadOnlySpanFromRva);
        Assert.Equal(
            20,
            ExecuteWithNode(
                compilation.ApplicationModule,
                assets.Directory,
                1));
    }

    // Roslyn creates byte tables with the span's pointer constructor; a length
    // guard and an element read of one fold to constant data, as CoreLib's
    // char.IsWhiteSpace reads Latin1CharInfo.
    private const string ByteTableSource = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private static ReadOnlySpan<byte> Flags => [0x80, 0x01, 0x80, 0x02];
            private static ReadOnlySpan<sbyte> Signed => [-1, 2, -3];
            private static ReadOnlySpan<bool> Truths => [true, false];

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static bool IsMarked(int c) => (uint)c < (uint)Flags.Length && (Flags[c] & 0x80) != 0;

            public static int Run(int input) =>
                (IsMarked(input) ? 100 : 0) + (IsMarked(input + 1) ? 10 : 0) +
                ((uint)input < (uint)Signed.Length ? Signed[input] : 7) + (Truths[input & 1] ? 1000 : 0);
        }
        """;

    [Fact]
    public void O3ReadsByteTablesAsConstantData()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ReadOnlySpanRvaBytes", ByteTableSource);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            Optimization: FinalWasmOptimization.O3));
        var entry = compilation.Program.Methods.Values.Single(method =>
            method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Run");

        Assert.DoesNotContain(entry.Body.Instructions, instruction =>
            instruction.Operation is CilOperation.Call or CilOperation.NewObject or CilOperation.LoadStaticFieldAddress);
        Assert.Equal(
            ["primitive:bool", "primitive:i1", "primitive:u1", "primitive:u1"],
            entry.Body.Instructions
                .Where(instruction => instruction.Operation == CilOperation.LoadStaticDataElement)
                .Select(instruction => Assert.IsType<CilOperand.ReadOnlySpanData>(instruction.Operand).ElementType.CanonicalName)
                .Order());
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, true, 0, 1099)]
    [InlineData(WasmTarget.Wasm32, true, 1, 12)]
    [InlineData(WasmTarget.Wasm32, true, 2, 1097)]
    [InlineData(WasmTarget.Wasm32, true, 3, 7)]
    [InlineData(WasmTarget.Wasm32, true, 4, 1007)]
    [InlineData(WasmTarget.Wasm64, true, 2, 1097)]
    [InlineData(WasmTarget.Wasm32, false, 3, 7)]
    public void ByteTablesReadAsDesktopDoes(WasmTarget target, bool optimize, int input, int expected)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        Assert.Equal(expected, executor.Execute(new CompilationScenario(
            $"ReadOnlySpanRvaBytes_{target}_{optimize}",
            ByteTableSource,
            "EntryPoint",
            Optimize: optimize,
            target,
            input,
            [])));
    }

    private const string LocalTableSource = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                ReadOnlySpan<double> table = [0.5, -0.5, 2.0];
                var picked = table[input & 1] + table[2] * table.Length;
                var total = (int)(picked * 4) + Sum(table);
                try
                {
                    return total + (int)table[input];
                }
                catch (IndexOutOfRangeException)
                {
                    return -total;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(ReadOnlySpan<double> values)
            {
                var sum = 0.0;
                foreach (var value in values) sum += value;
                return (int)(sum * 10);
            }
        }
        """;

    // A span local held a byref, so it lived in the value frame; one assigned
    // once from RVA data is read as that data's address and length instead.
    [Fact]
    public void O3ReadsAnRvaSpanLocalAsItsAddressAndLength()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ReadOnlySpanRvaLocal", LocalTableSource);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            Optimization: FinalWasmOptimization.O3));
        var entry = compilation.Program.Methods.Values.Single(method =>
            method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Run");

        Assert.DoesNotContain(entry.Body.Instructions, instruction =>
            instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.StoreLocal &&
            instruction.Operand is CilOperand.Index local &&
            entry.Body.LocalSignatureTypes[local.Value].CanonicalName.Contains("System.ReadOnlySpan`1", StringComparison.Ordinal));
        Assert.Contains(entry.Body.Instructions, instruction =>
            instruction.Operation == CilOperation.LoadStaticFieldAddress);
        // The copy passed to Sum is the same RVA span, created where it is read.
        Assert.Single(entry.Body.Instructions, instruction =>
            instruction.Operation == CilOperation.CreateReadOnlySpanFromRva);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, true, 0, 46)]
    [InlineData(WasmTarget.Wasm32, true, 1, 42)]
    [InlineData(WasmTarget.Wasm32, true, 5, -42)]
    [InlineData(WasmTarget.Wasm64, true, 1, 42)]
    [InlineData(WasmTarget.Wasm32, false, 5, -42)]
    public void RvaSpanLocalsReadAsDesktopDoes(WasmTarget target, bool optimize, int input, int expected)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        Assert.Equal(expected, executor.Execute(new CompilationScenario(
            $"ReadOnlySpanRvaLocal_{target}_{optimize}",
            LocalTableSource,
            "EntryPoint",
            Optimize: optimize,
            target,
            input,
            [])));
    }

    private const string LoopTableSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public static class EntryPoint
        {
            private static ReadOnlySpan<ulong> Table => [3, 5, 7, 11];

            public static int Run(int input)
            {
                var total = 0ul;
                for (var index = 0; index < 100; index++)
                {
                    var value = index + input;
                    total += (value & 8) != 0 ? 1 : Unsafe.Add(ref MemoryMarshal.GetReference(Table), value & 3) * (ulong)value;
                }
                return (int)total;
            }
        }
        """;

    // The table's span is made again in each iteration that reads the table. A loop that kept its address in a local of its own would hide the
    // span from the pass that reads it as constant data, and store it to the frame in every iteration.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALoopReadsATableWithoutMakingItsSpan(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ReadOnlySpanRvaLoop{optimization}", LoopTableSource);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            Optimization: optimization));
        var entry = compilation.Program.Methods.Values.Single(method =>
            method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Run");

        Assert.Equal([], entry.Body.Instructions
            .Select(instruction => instruction.Operation)
            .Where(operation => operation is CilOperation.CreateReadOnlySpanFromRva or CilOperation.LoadLocalAddress));
        Assert.Contains(entry.Body.Instructions, instruction => instruction.Operation == CilOperation.LoadStaticFieldAddress);
        int[] table = [3, 5, 7, 11];
        var expected = Enumerable.Range(2, 100).Sum(value => (value & 8) != 0 ? 1 : table[value & 3] * value);
        Assert.Equal(expected, ExecuteWithNode(compilation.ApplicationModule, assets.Directory, 2));
    }

    [Fact]
    public void O3EliminatesEveryReachableDecimalPowersTableView()
    {
        const string source = """
            public static class EntryPoint
            {
                public static int Run(int input) =>
                    decimal.GetBits(input / 100m)[0];
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource(
            "DecimalStaticDataElimination",
            source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            Optimization: FinalWasmOptimization.O3));
        var division = Assert.Single(
            compilation.Program.Methods.Values,
            method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "VarDecDiv");

        Assert.Equal(
            3,
            division.Body.Instructions.Count(instruction =>
                instruction.Operation == CilOperation.LoadStaticDataElement));
        Assert.DoesNotContain(division.Body.Instructions, instruction =>
            instruction.Operation == CilOperation.Call &&
            instruction.Operand is CilOperand.MethodInstance method &&
            method.Value.Definition.Name == "get_UInt32Powers10");
    }
}
