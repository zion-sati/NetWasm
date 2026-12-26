// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests;

public sealed class CompilationEmissionTests
{
    [Fact]
    public void RetainsTheEmissionAndItsLoweredMethods()
    {
        var result = new WasmModuleEmissionResult([], 0);
        var lowering = new WasmMethodLoweringResult(
            ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
            ImmutableDictionary<string, StructuredMethod>.Empty);

        var types = new NetWasm.Compiler.Symbols.RuntimeTypeSymbolTable([], [], []);
        var emission = new CompilationEmission(lowering, types, readsTypeNames: true, new(result), NetWasm.Compiler.Core.Numbering.ProgramNumbers.None, NoRuntimeIntrinsics.Instance);

        Assert.Same(result, emission.Result);
        Assert.Same(lowering, emission.Lowering);
        Assert.Same(NetWasm.Compiler.Core.Numbering.ProgramNumbers.None, emission.Numbers);
        Assert.Same(NoRuntimeIntrinsics.Instance, emission.Intrinsics);
        Assert.Same(types, emission.TypeSymbols);
        Assert.True(emission.ReadsTypeNames);
    }

    [Fact]
    public void RequiresItsParts()
    {
        var result = new WasmModuleEmissionResult([], 0);
        var lowering = new WasmMethodLoweringResult(
            ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
            ImmutableDictionary<string, StructuredMethod>.Empty);

        var types = new NetWasm.Compiler.Symbols.RuntimeTypeSymbolTable([], [], []);
        var placed = new NetWasm.Compiler.Pipeline.HotReload.PlacedModule(result);
        var numbers = NetWasm.Compiler.Core.Numbering.ProgramNumbers.None;
        var intrinsics = NoRuntimeIntrinsics.Instance;
        Assert.Throws<ArgumentNullException>("lowering", () => new CompilationEmission(null!, types, false, placed, numbers, intrinsics));
        Assert.Throws<ArgumentNullException>("typeSymbols", () => new CompilationEmission(lowering, null!, false, placed, numbers, intrinsics));
        Assert.Throws<ArgumentNullException>("placement", () => new CompilationEmission(lowering, types, false, null!, numbers, intrinsics));
        Assert.Throws<ArgumentNullException>("numbers", () => new CompilationEmission(lowering, types, false, placed, null!, intrinsics));
        Assert.Throws<ArgumentNullException>("intrinsics", () => new CompilationEmission(lowering, types, false, placed, numbers, null!));
    }
}
