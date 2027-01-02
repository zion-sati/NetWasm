// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

// What the call emitter itself decides, with every other actor replaced: one target or a dispatch on the type, and where
// the result ends up.
public sealed class VirtualDispatchCallEmitterOrderTests
{
    // One target runs without a type test only where every receiver runs one method (the flow's precise targets, or a
    // final method) and one case serves them all.
    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(false, true, true, true)]
    [InlineData(false, false, true, false)]
    [InlineData(true, false, false, false)]
    public void OneMethodForEveryReceiverRunsWithoutATypeTest(bool precise, bool final, bool shares, bool direct)
    {
        var method = Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.I4), isFinal: final);
        var target = new DispatchTargetModel(Reference("Derived"), method);
        var site = Site(method, target) with { PreciseTargets = precise };
        var request = Request(method, [CliValueKind.F8, CliValueKind.ManagedReference], 1, site: site, argumentBase: 1);
        var actors = new Actors(site, shares);
        var (audits, targets, code) = (new Audits(), new Targets(), new RecordingInstructionWriter());

        Emitter(actors, audits, targets).Emit(request, code, CreateFunctionIndexResolver());

        Assert.Equal(["i32 100", "i32 200", direct ? "i32 300" : "i32 500"], Written(code));
        Assert.Equal(!precise, actors.Exhaustive);
        Assert.Equal((site, ReceiverLocal, request.Instruction.Context.NumericTemporaryI4), audits.Audited);
        if (direct)
            Assert.Equal((Call(request), target), Assert.Single(targets.Emitted));
        else
            Assert.Equal((Call(request), Actors.Cases, target), actors.Dispatched);
        Assert.Equal([CliValueKind.F8, CliValueKind.I4], request.Instruction.Stack);
    }

    // A value type's address in the frame becomes its stack value, unless its fields stay in lanes.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReturnedValueIsLeftInItsFrameOrLanes(bool lanes)
    {
        var method = Method(0x06000030, Reference("Base"), new MethodSignatureModel(Value("Pair"), []));
        var site = Site(method, new DispatchTargetModel(Reference("Derived"), method));
        var request = Request(method, [CliValueKind.ManagedReference], 1, site: site, context: ValueContext(24, lanes));
        var actors = new Actors(site, shares: false);
        var code = new RecordingInstructionWriter();

        Emitter(actors, new Audits(), new Targets()).Emit(request, code, CreateFunctionIndexResolver());

        string[] address = [$"get {request.Instruction.Context.ValueFrame}", "i32 24", Op(WasmOpcodes.I32Add), $"set {Slot(request, 0, CliValueKind.ValueType)}"];
        Assert.Equal(["i32 100", "i32 200", "i32 500", .. lanes ? [] : address], Written(code));
        Assert.Equal(Call(request, returnsValue: true, returnOffset: lanes ? 0 : 24), actors.Dispatched!.Value.Call);
        Assert.Equal([CliValueKind.ValueType], request.Instruction.Stack);
    }

    [Fact]
    public void ACallReturningNothingLeavesNothing()
    {
        var method = Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));
        var site = Site(method, new DispatchTargetModel(Reference("Derived"), method));
        var request = Request(method, [CliValueKind.ManagedReference], 1, site: site);

        Emitter(new Actors(site, shares: false), new Audits(), new Targets()).Emit(request, new RecordingInstructionWriter(), CreateFunctionIndexResolver());

        Assert.Empty(request.Instruction.Stack);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var method = Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));
        var request = Request(method, [CliValueKind.ManagedReference], 1);
        var emitter = Emitter(new Actors(Site(method), shares: false), new Audits(), new Targets());
        var code = new RecordingInstructionWriter();

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, code, CreateFunctionIndexResolver()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(request, null!, CreateFunctionIndexResolver()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(request, code, null!));
    }

    private static VirtualDispatchCallEmitter Emitter(Actors actors, Audits audits, Targets targets)
    {
        var layouts = new RecordingLayoutProvider();
        return new(layouts, actors, actors, actors, actors, new Receivers(), audits, targets, actors, CreateValueFrameAddresses(layouts));
    }

    // The site, a plan whose fallback is the site's first target, one fixed case, and a dispatch on the type that marks 500.
    private sealed class Actors(DispatchCallSiteModel site, bool shares) : IDispatchCallSiteReader, IVirtualDispatchEmissionPlanBuilder,
        IVirtualDispatchCasePlanner, IVirtualDispatchCaseSharing, IReceiverTypeDispatchEmitter
    {
        public static ImmutableArray<VirtualDispatchCase> Cases { get; } = [new(new(Reference("Case"),
            Method(0x06000033, Reference("Case"), MethodSignatureModel.Create(CliValueKind.Void))), Numbers.Type(4), Numbers.Type(6))];

        public bool? Exhaustive { get; private set; }
        public (DispatchCall Call, ImmutableArray<VirtualDispatchCase> Cases, DispatchTargetModel? Fallback)? Dispatched { get; private set; }

        public DispatchCallSiteModel Read(InstructionEmissionRequest request) => site;

        public VirtualDispatchEmissionPlan Build(MethodInstanceModel declaration, ImmutableArray<DispatchTargetModel> targets, bool exhaustive)
        {
            Exhaustive = exhaustive;
            return new(site.Targets, site.Targets[0]);
        }

        public ImmutableArray<VirtualDispatchCase> Plan(
            ImmutableArray<DispatchTargetModel> checkedTargets, ImmutableArray<DispatchTargetModel> receivers, bool exhaustive)
        {
            Assert.Equal(Exhaustive, exhaustive);
            return Cases;
        }

        public bool SharesOneCase(ImmutableArray<DispatchTargetModel> targets) => shares;

        public void Emit(DispatchCall call, ImmutableArray<VirtualDispatchCase> cases, DispatchTargetModel? fallback,
            IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
        {
            Dispatched = (call, cases, fallback);
            Mark(code, 500);
        }
    }
}
