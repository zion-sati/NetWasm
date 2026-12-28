// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class SlottedFunctionSelectorTests
{
    private static readonly EntityKey Own = ValidationTestData.Program().EntryPoint!.Key;
    private static readonly CompilerOptions Options = EmissionFixtures.Options with { HotReloadAssemblies = [Own.Assembly.Name] };

    // What the runtime calls for the program's filters and finalizers, what readies the runtime, and what registers the Type objects edits add.
    private static readonly ModuleParts Parts = new(ImmutableDictionary<string, int>.Empty, [], [], 0) { RuntimeDispatchers = [7], StartFunctions = [6], AddedTypeObjectFunctions = [5] };
    private static readonly FunctionIndexMap NoFunctions = new(ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty,
        ImmutableDictionary<string, WasmFunctionIndex>.Empty, ImmutableDictionary<string, WasmFunctionIndex>.Empty,
        ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty);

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

        Assert.Equal([5, 6, 7, 8, 9, 10, 12, 14], Selector().Select(Options, program, NoRuntimeIntrinsics.Instance, functions, Parts));
        Assert.Empty(Selector().Select(EmissionFixtures.Options, program, NoRuntimeIntrinsics.Instance, functions, Parts));
    }

    // Another assembly's method whose body rests on what the program never does, plain or constructed: an edit may do it.
    [Fact]
    public void SelectsTheMethodsAReductionRewrote()
    {
        var other = new EntityKey(new("Library"), 0x06000001);
        var second = other with { MetadataToken = 0x06000002 };
        var (reduced, source) = (Body(other), Body(second));
        var functions = new FunctionIndexMap(
            ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(other, new(11)).Add(second, new(12)),
            ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("reduced", new(13)).Add("kept", new(14)),
            ImmutableDictionary<string, WasmFunctionIndex>.Empty, ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty);
        var program = ValidationTestData.Program() with
        {
            Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(other, reduced)
                .Add(second, source).ToProgramDictionary(),
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty
                .Add("reduced", reduced).Add("kept", reduced).ToProgramDictionary(),
            ReducedMethods = ["reduced", reduced.Method.CanonicalName],
        };

        Assert.Equal([5, 6, 7, 11, 13], Selector().Select(Options, program, NoRuntimeIntrinsics.Instance, functions, Parts));

        static ManagedMethodBody Body(EntityKey key) => ValidationTestData.ManagedMethodBody(
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())], ValidationTestData.ManagedMethodBody().Method.Definition with { Key = key });
    }

    [Fact]
    public void NeedsItsInputsOnlyInAHotReloadBuild()
    {
        var program = ValidationTestData.Program();
        var selector = Selector();

        Assert.Empty(selector.Select(EmissionFixtures.Options, program, NoRuntimeIntrinsics.Instance, null, null));
        Assert.Throws<ArgumentNullException>("options", () => { selector.Select(null!, program, NoRuntimeIntrinsics.Instance, null, null); });
        Assert.Throws<ArgumentNullException>("program", () => { selector.Select(Options, null!, NoRuntimeIntrinsics.Instance, null, null); });
        Assert.Throws<ArgumentNullException>("intrinsics", () => { selector.Select(Options, program, null!, null, null); });
        Assert.Throws<ArgumentNullException>("functions", () => { selector.Select(Options, program, NoRuntimeIntrinsics.Instance, null, Parts); });
        Assert.Throws<ArgumentNullException>("parts", () => { selector.Select(Options, program, NoRuntimeIntrinsics.Instance, NoFunctions, null); });
    }

    [Fact]
    public void SelectsTheMethodsThatDispatchInTheirOwnCode()
    {
        var other = new EntityKey(new("Library"), 0x06000001);
        var body = ValidationTestData.ManagedMethodBody(
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())], ValidationTestData.ManagedMethodBody().Method.Definition with { Key = other });
        var functions = NoFunctions with
        {
            ConstructedMethods = ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("dispatches", new(13)).Add("calls", new(14)),
        };
        var program = ValidationTestData.Program() with
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("dispatches", body).Add("calls", body).ToProgramDictionary(),
        };

        Assert.Equal([5, 6, 7, 13], Selector("dispatches").Select(Options, program, NoRuntimeIntrinsics.Instance, functions, Parts));
        Assert.Throws<ArgumentNullException>("editDependent", static () => new SlottedFunctionSelector(null!));
    }

    private static SlottedFunctionSelector Selector(params string[] dispatching) => new([new KnownCallers([]), new KnownCallers(dispatching)]);

    private sealed class KnownCallers(string[] names) : IEditDependentMethodFinder
    {
        public IReadOnlySet<string> Find(ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics) => new HashSet<string>(names, StringComparer.Ordinal);
    }
}
