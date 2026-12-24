// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.ExpressionIntrinsicEmissionFixture;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ObjectArrayDelegateAdapterIntrinsicEmitterTests
{
    [Theory]
    [InlineData("plans")]
    [InlineData("roots")]
    [InlineData("unsupported")]
    [InlineData("allocation")]
    [InlineData("fields")]
    public void ConstructorRejectsMissingDependency(string dependency)
    {
        var error = Assert.Throws<ArgumentNullException>(() => new ObjectArrayDelegateAdapterIntrinsicEmitter(
            dependency == "plans" ? null! : new Plans(),
            dependency == "roots" ? null! : new ExpressionIntrinsicEmissionFixture(false).Roots,
            dependency == "unsupported" ? null! : new Steps(new List<string>(), "unsupported"),
            dependency == "allocation" ? null! : new Steps(new List<string>(), "allocation"),
            dependency == "fields" ? null! : new Steps(new List<string>(), "fields")));

        Assert.Equal(dependency, error.ParamName);
    }

    [Fact]
    public void EmitRejectsNullArgumentsBeforeReadingThePlan()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var plans = new Plans();
        var emitter = Create(fixture, plans, new List<string>());

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, fixture.Writer));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(
            fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate), null!));
        Assert.Equal(0, plans.Reads);
    }

    [Fact]
    public void ASupportedPlanPublishesRootsThenAllocatesThenFillsTheDelegate()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var steps = new List<string>();
        var plan = Plan(supported: true);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, plan.Factory, plan);

        Create(fixture, new Plans(plan), steps, onRoots: () => steps.Add("roots")).Emit(request, fixture.Writer);

        Assert.Equal(["roots", "allocation", "fields"], steps);
        Assert.Equal(1, fixture.RootCount);
        Assert.Same(request.Instruction, fixture.PublishedRequest);
    }

    [Fact]
    public void AnUnsupportedPlanPublishesRootsThenCallsTheRejectionTarget()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var steps = new List<string>();
        var plan = Plan(supported: false);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, plan.Factory, plan);

        Create(fixture, new Plans(plan), steps).Emit(request, fixture.Writer);

        Assert.Equal(["unsupported"], steps);
        Assert.Equal(1, fixture.RootCount);
    }

    [Fact]
    public void AContradictoryPlanFailsBeforeAnyRootIsPublished()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate);

        Assert.Throws<CompilerException>(() => Create(fixture, new Plans(null), new List<string>()).Emit(request, fixture.Writer));
        Assert.Equal(0, fixture.RootCount);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void ComposedOfItsActorsPublishesRootsAndCreatesDelegateOrCallsRejectionTarget(
        bool memory64,
        bool supported,
        bool scalarFactoryResult)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64);
        var factory = Method(
            "Factory",
            scalarFactoryResult ? CliValueKind.I4 : CliValueKind.ManagedReference,
            parameters: [CliValueKind.ManagedReference]);
        var plan = new ObjectArrayDelegateAdapterPlan(factory, Type("Delegate"),
            Method("Invoke", CliValueKind.I4), Method("Adapter", CliValueKind.I4), supported);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, factory, plan);

        new ObjectArrayDelegateAdapterIntrinsicEmitter(
            new DelegateAdapterPlanReader(),
            fixture.Roots,
            new DelegateAdapterUnsupportedEmitter(),
            new DelegateAdapterAllocationEmitter(
                new AddressInstructionEmitter(fixture.Layouts), fixture.Layouts, fixture.Imports, fixture.Exceptions),
            new DelegateAdapterFieldsEmitter(fixture.Layouts, fixture.Layouts)).Emit(request, fixture.Writer);

        Assert.Equal(1, fixture.RootCount);
        Assert.Same(request.Instruction, fixture.PublishedRequest);
        Assert.Equal([plan.Target], fixture.Functions.Methods);
        if (!supported)
        {
            Assert.Equal<WasmInstruction>(
                [Local(WasmOpcodes.Call, 71), WasmInstruction.NoOperand(WasmOpcodes.Unreachable)],
                fixture.Code);
            return;
        }
        Assert.Equal(Local(WasmOpcodes.LocalSet, request.Local(0, CliValueKind.ManagedReference)), fixture.Code[^1]);
        Assert.Equal([ManagedExceptionKind.OutOfMemory], fixture.Exceptions.Kinds);
        Assert.Equal(Local(WasmOpcodes.LocalGet, request.Local(0, CliValueKind.ManagedReference)), fixture.Code[10]);
        Assert.Equal(71, fixture.Code[13].Operand!.SignedValue);
        Assert.Equal(WasmOpcodes.I32Store, fixture.Code[14].Opcode);
    }

    private static ObjectArrayDelegateAdapterPlan Plan(bool supported)
    {
        var factory = Method("Factory", CliValueKind.ManagedReference, parameters: [CliValueKind.ManagedReference]);
        return new(factory, Type("Delegate"), Method("Invoke", CliValueKind.I4), Method("Adapter", CliValueKind.I4), supported);
    }

    private static ObjectArrayDelegateAdapterIntrinsicEmitter Create(
        ExpressionIntrinsicEmissionFixture fixture, Plans plans, List<string> steps, Action? onRoots = null) => new(
        plans,
        onRoots is null ? fixture.Roots : new Rooted(fixture.Roots, onRoots),
        new Steps(steps, "unsupported"),
        new Steps(steps, "allocation"),
        new Steps(steps, "fields"));

    private sealed class Plans(ObjectArrayDelegateAdapterPlan? plan = null) : IDelegateAdapterPlanReader
    {
        public int Reads { get; private set; }

        public ObjectArrayDelegateAdapterPlan Read(RuntimeIntrinsicEmissionRequest request)
        {
            Reads++;
            return plan ?? throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract, "no plan"));
        }
    }

    private sealed class Steps(List<string> steps, string name) :
        IDelegateAdapterUnsupportedEmitter, IDelegateAdapterAllocationEmitter, IDelegateAdapterFieldsEmitter
    {
        public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, ObjectArrayDelegateAdapterPlan plan) =>
            steps.Add(name);
    }

    private sealed class Rooted(IRootPublicationEmitter inner, Action onEmit) : IRootPublicationEmitter
    {
        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, bool constructorCall = false)
        {
            onEmit();
            inner.Emit(request, code, constructorCall);
        }
    }
}
