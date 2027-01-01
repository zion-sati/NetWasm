// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class AddedDelegateFunctionEmitterTests
{
    private static readonly WasmFunctionType Takes = WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4);
    private static readonly WasmFunctionType Gives = WasmFunctionType.Create(CliValueKind.F8);
    private static readonly WasmFunctionType Plain = WasmFunctionType.Create(CliValueKind.Void);

    // A type the module has, by its first place, and those it lacks, each once after them.
    [Fact]
    public void EachCalledTypeIsNamedByItsPlaceInTheModule()
    {
        var (functions, targets) = (new Functions(), new Targets([Takes, Gives, Plain]));
        var invokes = ImmutableArray.Create(Method(), Method());
        var indices = new FunctionIndexMap([], [], [], []);
        var guards = Lookups.NoEntries<string, StaticInitializerGuard>();
        var resolver = EmitterTestSupport.CreateFunctionIndexResolver(new FakeProgram());

        var code = Emitter(functions, targets).Emit(new(invokes, indices, [Bytes(Plain), Bytes(Takes), Bytes(Takes)]), guards, resolver);

        Assert.Equal([Bytes(Gives)], code.CallTypes);
        Assert.Equal("appended", Assert.Single(code.Functions).Name);
        Assert.Equal([(Takes, 1), (Gives, 3), (Plain, 0)], functions.Target!.KeptTargetTypes.Types.Select(static type => (type.Type, type.Index)));
        Assert.Equal(3, functions.Target.KeptTargetTypes.IndexOf(WasmFunctionType.Create(CliValueKind.F8)));
        Assert.Empty(functions.Target.Bindings);
        Assert.Same(guards, functions.Target.StaticInitializerGuards);
        Assert.Equal((invokes, indices, resolver), (functions.Invokes, functions.Indices, functions.Resolver));
        Assert.Equal((invokes, PatchReserve.HotReload), (targets.Invokes, targets.Reserve));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (functions, targets) = (new Functions(), new Targets([]));
        var added = new AddedDelegates([], new([], [], [], []), []);
        var guards = Lookups.NoEntries<string, StaticInitializerGuard>();
        var resolver = EmitterTestSupport.CreateFunctionIndexResolver(new FakeProgram());

        Assert.Throws<ArgumentNullException>("added", () => Emitter(functions, targets).Emit(null!, guards, resolver));
        Assert.Throws<ArgumentNullException>("guards", () => Emitter(functions, targets).Emit(added, null!, resolver));
        Assert.Throws<ArgumentNullException>("functions", () => Emitter(functions, targets).Emit(added, guards, null!));
        Assert.Throws<ArgumentNullException>("functions", () => new AddedDelegateFunctionEmitter(null!, targets, new RecordingLayoutProvider()));
        Assert.Throws<ArgumentNullException>("targets", () => new AddedDelegateFunctionEmitter(functions, null!, new RecordingLayoutProvider()));
        Assert.Throws<ArgumentNullException>("layouts", () => new AddedDelegateFunctionEmitter(functions, targets, null!));
        Assert.Throws<ArgumentNullException>("type", () => KeptTargetTypes.None.IndexOf(null!));
    }

    private static AddedDelegateFunctionEmitter Emitter(Functions functions, Targets targets) => new(functions, targets, new RecordingLayoutProvider(WasmTargetLayout.Wasm32));

    private static byte[] Bytes(WasmFunctionType type) => WasmFunctionTypeBytes.Encode(type, WasmTargetLayout.Wasm32);

    private static MethodInstanceModel Method()
    {
        var definition = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);
        return new(definition, CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Tests", "Callback", isValueType: false), [], definition.Signature);
    }

    private sealed class Functions : IDelegateFunctionAppender
    {
        public DelegateInvokeTarget? Target { get; private set; }
        public ImmutableArray<MethodInstanceModel> Invokes { get; private set; }
        public FunctionIndexMap? Indices { get; private set; }
        public IFunctionIndexResolver? Resolver { get; private set; }

        public void Append(IList<WasmFunctionDefinition> functions, ImmutableArray<MethodInstanceModel> invokes, DelegateInvokeTarget target,
            FunctionIndexMap indices, IFunctionIndexResolver functionIndices)
        {
            functions.Add(new("appended", Plain, [1]));
            (Invokes, Target, Indices, Resolver) = (invokes, target, indices, functionIndices);
        }
    }

    private sealed class Targets(ImmutableArray<WasmFunctionType> types) : IKeptDelegateTargetTypeReader
    {
        public ImmutableArray<MethodInstanceModel> Invokes { get; private set; }
        public PatchReserve? Reserve { get; private set; }

        public ImmutableArray<WasmFunctionType> Read(ImmutableArray<MethodInstanceModel> invokes, PatchReserve reserve)
        {
            (Invokes, Reserve) = (invokes, reserve);
            return types;
        }
    }
}
