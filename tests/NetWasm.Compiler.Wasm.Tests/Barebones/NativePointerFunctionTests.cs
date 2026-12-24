// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

public sealed class NativePointerFunctionTests
{
    private static readonly NativeCallbackPlan Callbacks = new(
    [
        BarebonesModuleEmitterTests.Callback("first", true), BarebonesModuleEmitterTests.Callback("exported", false),
        BarebonesModuleEmitterTests.Callback("second", true, named: false),
    ]);

    private static readonly ImmutableArray<NativeCallTrampoline> Trampolines =
    [
        new("call_v", WasmFunctionType.Create(CliValueKind.Void, CliValueKind.NativeInt), new(3)),
        new("call_di", WasmFunctionType.Create(CliValueKind.F8, CliValueKind.I4, CliValueKind.NativeInt), new(4)),
    ];

    [Fact]
    public void AnAddressIsTheMethodsElementAndACallNamesItsType()
    {
        var functions = Append(WasmTarget.Wasm32);

        Assert.Equal(["address_first", "address_second", "call_v", "call_di"], functions.Select(static function => function.Name));
        Assert.All(functions[..2], static function => Assert.True(function.Type.SameAs(WasmFunctionType.Create(CliValueKind.NativeInt))));
        Assert.Equal([0, 0x41, 1, 0x0b], functions[0].Body);
        Assert.Equal([0, 0x41, 2, 0x0b], functions[1].Body);
        Assert.Equal([Trampolines[0].Type, Trampolines[1].Type], functions[2..].Select(static function => function.Type));
        Assert.Equal([0, 0x20, 0, 0x11, 0, 0, 0x0b], functions[2].Body);
        Assert.Equal([0, 0x20, 0, 0x20, 1, 0x11, 1, 0, 0x0b], functions[3].Body);
    }

    // A 64-bit program's table is numbered in 64 bits.
    [Fact]
    public void APointerOf64BitsIsTheElementsNumber()
    {
        var functions = Append(WasmTarget.Wasm64);

        Assert.Equal([0, 0x42, 2, 0x0b], functions[1].Body);
        Assert.Equal([0, 0x20, 0, 0x20, 1, 0x11, 1, 0, 0x0b], functions[3].Body);
    }

    [Fact]
    public void TheTableHoldsTheAddressedMethodsAndTheTypesCalled()
    {
        var planner = new FunctionTablePlanner();
        var entryPoints = new Dictionary<string, int> { ["first"] = 20, ["exported"] = 21, ["second"] = 22 };

        var table = planner.Plan(Callbacks, Trampolines, entryPoints)!;

        Assert.Equal([20, 22], table.Functions);
        Assert.Equal(2, table.CallTypes.Length);
        Assert.True(table.CallTypes[0].SameAs(WasmFunctionType.Create(CliValueKind.Void)));
        Assert.True(table.CallTypes[1].SameAs(WasmFunctionType.Create(CliValueKind.F8, CliValueKind.I4)));
        Assert.Empty(planner.Plan(Callbacks, [], entryPoints)!.CallTypes);
        Assert.Empty(planner.Plan(NativeCallbackPlan.Empty, Trampolines, entryPoints)!.Functions);
        Assert.Null(planner.Plan(new([BarebonesModuleEmitterTests.Callback("exported", false)]), [], entryPoints));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var layouts = new RecordingLayoutProvider();
        var writers = new GeneratedFunctionWriterFactory();
        var appender = new NativePointerFunctionAppender(layouts, writers);
        var planner = new FunctionTablePlanner();

        Assert.Throws<ArgumentNullException>("layouts", () => new NativePointerFunctionAppender(null!, writers));
        Assert.Throws<ArgumentNullException>("writers", () => new NativePointerFunctionAppender(layouts, null!));
        Assert.Throws<ArgumentNullException>("functions", () => appender.Append(null!, Callbacks, Trampolines));
        Assert.Throws<ArgumentNullException>("callbacks", () => appender.Append([], null!, Trampolines));
        Assert.Throws<ArgumentNullException>("callbacks", () => planner.Plan(null!, Trampolines, new Dictionary<string, int>()));
        Assert.Throws<ArgumentNullException>("entryPoints", () => planner.Plan(Callbacks, Trampolines, null!));
    }

    private static List<WasmFunctionDefinition> Append(WasmTarget target)
    {
        var functions = new List<WasmFunctionDefinition>();
        new NativePointerFunctionAppender(new RecordingLayoutProvider(WasmTargetLayout.For(target)), new GeneratedFunctionWriterFactory())
            .Append(functions, Callbacks, Trampolines);
        return functions;
    }
}
