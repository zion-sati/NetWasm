// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class SlottedFunctionSelectorTests
{
    private static readonly EntityKey Own = ValidationTestData.Program().EntryPoint!.Key;
    private static readonly CompilerOptions Options = EmissionFixtures.Options with { HotReloadAssemblies = [Own.Assembly.Name] };

    // Its own methods, generic ones too, and every function written for the whole program's delegates and shared calls.
    // Another assembly's method, plain or generic, is called directly, and one that emission left out has no slot.
    [Fact]
    public void SelectsOwnMethodsAndProgramWideFunctionsInOrder()
    {
        var other = new EntityKey(new("Library"), 0x06000001);
        var body = ValidationTestData.ManagedMethodBody();
        var foreign = ValidationTestData.ManagedMethodBody(
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())], body.Method.Definition with { Key = other });
        var program = ValidationTestData.Program() with
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty
                .Add("own", body).Add("left out", body).Add("foreign", foreign).ToProgramDictionary(),
        };
        var functions = new FunctionIndexMap(
            ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(Own, new(12)).Add(other, new(11)),
            ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("own", new(14)).Add("foreign", new(13)),
            ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("Action", new(9)),
            ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(new(new("Host"), 1), new(1)))
        {
            DelegateMulticastHelpers = ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("Action", new(10)),
            SharedVirtualDispatches = ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("Object::ToString", new(8)),
        };

        Assert.Equal([8, 9, 10, 12, 14], new SlottedFunctionSelector().Select(Options, program, functions));
        Assert.Empty(new SlottedFunctionSelector().Select(EmissionFixtures.Options, program, functions));
    }

    [Fact]
    public void NeedsItsInputsOnlyInAHotReloadBuild()
    {
        var program = ValidationTestData.Program();
        var selector = new SlottedFunctionSelector();

        Assert.Empty(selector.Select(EmissionFixtures.Options, program, null));
        Assert.Throws<ArgumentNullException>("options", () => { selector.Select(null!, program, null); });
        Assert.Throws<ArgumentNullException>("program", () => { selector.Select(Options, null!, null); });
        Assert.Throws<ArgumentNullException>("functions", () => { selector.Select(Options, program, null); });
    }
}
