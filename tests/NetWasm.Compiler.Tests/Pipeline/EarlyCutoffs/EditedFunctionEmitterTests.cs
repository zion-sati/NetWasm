// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The last compile's module imports two functions and ends at function 9.
public sealed class EditedFunctionEmitterTests
{
    private static readonly MethodInstanceModel Own = Method(0x06000001);
    private static readonly MethodInstanceModel Generic = Instantiation(0x06000002);
    private static readonly MethodInstanceModel New = Method(0x06000003);
    private static readonly MethodInstanceModel Declared = Method(0x06000004, isVirtual: true);
    private static readonly WasmFunctionType Takes = new([CliValueKind.I4], CliValueKind.Void);

    private readonly List<ManagedBodySource> _sources = [];
    private readonly List<WasmFunctionDefinition> _validated = [];

    // A function the module has gets a body, by its place among the defined ones; one it lacks comes after them, in index order.
    [Fact]
    public void EachFunctionTakesItsPlaceInTheModule()
    {
        var written = Written(Edited(EditedMethodFixtures.Analysis(New), EditedMethodFixtures.Analysis(Own), EditedMethodFixtures.Analysis(Generic)), New) with
        {
            Dispatches = [new(Declared, [])],
        };

        Assert.True(Emit(written).Holds(out var patch, out _));

        Assert.Equal([(1, "own"), (4, "generic")], patch.Bodies.OrderBy(static body => body.Key).Select(static body => (body.Key, Named(body.Value))));
        Assert.Equal(["dispatch", "new"], patch.Appended.Select(static function => Named(function.Body)));
        Assert.All(patch.Appended, function => Assert.Equal(WasmFunctionTypeBytes.Encode(Takes, WasmTargetLayout.Wasm32), function.Type));
        Assert.Equal([3, 6, 10, 11], patch.Content.Functions);
        Assert.Equal([null, null, Generic], _sources.Select(static source => source.Instance));
        Assert.Equal(4, _validated.Count);
    }

    [Fact]
    public void AMethodWithoutAFunctionIsAnObstacle()
    {
        var lost = Method(0x06000009);

        Assert.False(Emit(Written(Edited(EditedMethodFixtures.Analysis(lost)))).Holds(out _, out var obstacle));

        Assert.Equal($"{lost.CanonicalName} has no function in the last compile's module", obstacle);
        Assert.Empty(_validated);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (emitter, lowering, maps, kept, metadata) = (Emitter(), Lowering(), RootMaps(), Kept(), EditedMethodFixtures.Metadata());
        var written = Written(Edited());

        Assert.Throws<ArgumentNullException>("written", () => emitter.Emit(null!, lowering, maps, null!, kept, metadata, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("lowering", () => emitter.Emit(written, null!, maps, null!, kept, metadata, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("rootMaps", () => emitter.Emit(written, lowering, null!, null!, kept, metadata, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("kept", () => emitter.Emit(written, lowering, maps, null!, null!, metadata, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("metadata", () => emitter.Emit(written, lowering, maps, null!, kept, null!, WasmTarget.Wasm32));
    }

    private CutoffFinding<EditedMethodPatch> Emit(WrittenMethods written) =>
        Emitter().Emit(written, Lowering(), RootMaps(), null!, Kept(), EditedMethodFixtures.Metadata(), WasmTarget.Wasm32);

    private EditedFunctionEmitter Emitter() => new(
        EmissionFixtures.Fake<IReplayMethodEmitterFactory>((_, _) => new Bodies(_sources)),
        EmissionFixtures.Fake<IWasmFunctionLimitValidator>((_, arguments) =>
        {
            _validated.AddRange((IReadOnlyList<WasmFunctionDefinition>)arguments[0]!);
            return null;
        }));

    private static WasmMethodLoweringResult Lowering() => new(
        ImmutableDictionary<EntityKey, StructuredMethod>.Empty.Add(Own.Definition.Key, null!).Add(New.Definition.Key, null!),
        ImmutableDictionary<string, StructuredMethod>.Empty.Add(Generic.CanonicalName, null!));

    private static Dictionary<string, MethodRootMap> RootMaps() => new[] { Own, Generic, New }.ToDictionary(static method => method.CanonicalName,
        static method => new MethodRootMap(method.Definition.Key, ImmutableDictionary<RootSource, int>.Empty, ImmutableDictionary<int, SafepointRootMap>.Empty));

    private static KeptCompilation Kept() => new(new([], [], [], []), new("", 96, StageFixtures.Manifest, [], [], null, false, null, null),
        Plans(Program(Own), ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(Declared.CanonicalName, new(10))), new(new(UnitStore.Empty), new(Last())),
        new(new Dictionary<string, int> { [Own.CanonicalName] = 3, [Generic.CanonicalName] = 6, [New.CanonicalName] = 11 }, 2))
    { AppendedFrom = 10 };

    private static string Named(byte[] body) => System.Text.Encoding.UTF8.GetString(body);

    // Each body is the name of what it was written for.
    private sealed class Bodies(List<ManagedBodySource> sources) : IReplayMethodEmitter
    {
        public WasmFunctionDefinition Emit(ManagedBodySource source)
        {
            sources.Add(source);
            return Body(source.Instance is not null ? "generic" : source.Definition == Own.Definition.Key ? "own" : "new");
        }

        public WasmFunctionDefinition Emit(SharedVirtualDispatchPlan dispatch) => Body("dispatch");

        public void Dispose() { }

        private static WasmFunctionDefinition Body(string name) => new(name, Takes, System.Text.Encoding.UTF8.GetBytes(name));
    }
}
