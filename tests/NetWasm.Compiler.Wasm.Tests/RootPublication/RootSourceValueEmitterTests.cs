// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

public sealed class RootSourceValueEmitterTests
{
    private sealed class MarkingAddresses : IValueFrameAddressEmitter
    {
        public List<int> Offsets { get; } = [];

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int offset)
        {
            Offsets.Add(offset);
            code.Write(RootPublicationFixtures.Marker(66));
        }

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, FilterCapture capture) =>
            throw new NotSupportedException();
    }

    private sealed class MarkingAnchors : IStackStorageAnchorValueEmitter
    {
        public List<int> Anchors { get; } = [];

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int anchor)
        {
            Anchors.Add(anchor);
            code.Write(RootPublicationFixtures.Marker(55));
        }
    }

    private sealed class FixedLocal(int local) : IRootSourceLocalFinder
    {
        public List<RootSource> Asked { get; } = [];

        public int Find(MethodEmissionContext context, RootSource source)
        {
            Asked.Add(source);
            return local;
        }
    }

    private sealed record Run(ImmutableArray<WasmInstruction> Code, MarkingAddresses Addresses, MarkingAnchors Anchors, FixedLocal Locals);

    private static Run Emit(WasmTarget target, MethodEmissionContext context, RootSource source)
    {
        var addresses = new MarkingAddresses();
        var anchors = new MarkingAnchors();
        var locals = new FixedLocal(21);
        var code = new RecordingInstructionWriter();
        new RootSourceValueEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)), addresses, anchors, locals)
            .Emit(code, context, source);
        return new(code.ToInstructions(), addresses, anchors, locals);
    }

    private static WasmInstruction LocalGet(uint local) =>
        WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(local));

    private static byte LoadOpcode(WasmTarget target) => target == WasmTarget.Wasm32 ? WasmOpcodes.I32Load : WasmOpcodes.I64Load;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAnchorIsItsBackingAddressAndReadsNothingThroughIt(WasmTarget target)
    {
        var run = Emit(target, CreateMethodEmissionContext(), new(RootSourceKind.StackStorageAnchor, 4));

        Assert.Equal([RootPublicationFixtures.Marker(55)], run.Code);
        Assert.Equal([4], run.Anchors.Anchors);
        Assert.Empty(run.Locals.Asked);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ASourceInALocalIsReadFromTheLocalTheFinderNames(WasmTarget target)
    {
        var run = Emit(target, CreateMethodEmissionContext(), new(RootSourceKind.Argument, 1));

        Assert.Equal([LocalGet(21)], run.Code);
        Assert.Equal([new RootSource(RootSourceKind.Argument, 1)], run.Locals.Asked);
    }

    [Theory]
    [InlineData(RootSourceKind.EvaluationStack)]
    [InlineData(RootSourceKind.ManagedAddressEvaluationStack)]
    [InlineData(RootSourceKind.AllocationTemporary)]
    public void ASourceThatNoVariableHoldsIsNeverReadFromTheEnvironment(RootSourceKind kind)
    {
        var slot = new CapturedSlot(false, 1);
        var context = CreateMethodEmissionContext() with
        {
            FilterEnvironment = new(32, 0, 0, ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(slot,
                new(slot, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), 24, []))),
        };

        var run = Emit(WasmTarget.Wasm32, context, new(kind, 1));

        Assert.Equal([LocalGet(21)], run.Code);
        Assert.Empty(run.Addresses.Offsets);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AFieldOfAHeldValueIsLoadedFromItsOffset(WasmTarget target)
    {
        var run = Emit(target, CreateMethodEmissionContext(), new(RootSourceKind.Local, 1, 12));

        Assert.Equal(2, run.Code.Length);
        Assert.Equal(LocalGet(21), run.Code[0]);
        Assert.Equal(LoadOpcode(target), run.Code[1].Opcode);
        Assert.Equal(12u, run.Code[1].Operand.Offset);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ASpilledScalarLocalIsLoadedFromItsFrameSlot(WasmTarget target)
    {
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(0, [], [], [], ImmutableHashSet<int>.Empty.Add(1)),
        };

        var spilled = Emit(target, context, new(RootSourceKind.Local, 1));
        var held = Emit(target, context, new(RootSourceKind.Local, 2));

        Assert.Equal(LoadOpcode(target), spilled.Code[1].Opcode);
        Assert.Equal(0u, spilled.Code[1].Operand.Offset);
        Assert.Equal([LocalGet(21)], held.Code);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedReference)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedReference)]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ValueType)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ValueType)]
    public void ACapturedVariableIsReadFromTheEnvironmentNotItsParentLocal(WasmTarget target, CliValueKind kind)
    {
        var slot = new CapturedSlot(false, 3);
        var type = kind == CliValueKind.ValueType
            ? CliTypeIdentity.Named(new AssemblyIdentity("RootPublicationTests"), "Test", "Pair", true)
            : CliTypeIdentity.FromStackKind(kind);
        var context = CreateMethodEmissionContext() with
        {
            FilterEnvironment = new(32, 0, 0, ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(slot, new(slot, type, 16, []))),
        };

        var run = Emit(target, context, new(RootSourceKind.ManagedAddressLocal, 3));

        Assert.Equal([16], run.Addresses.Offsets);
        Assert.Empty(run.Locals.Asked);
        // A captured reference is read from its environment slot; a captured value is its own address.
        Assert.Equal(kind == CliValueKind.ValueType ? 1 : 2, run.Code.Length);
        if (kind != CliValueKind.ValueType)
        {
            Assert.Equal(LoadOpcode(target), run.Code[1].Opcode);
            Assert.Equal(0u, run.Code[1].Operand.Offset);
        }
    }

    [Fact]
    public void ACapturedArgumentIsReadFromTheEnvironment()
    {
        var slot = new CapturedSlot(true, 2);
        var context = CreateMethodEmissionContext() with
        {
            FilterEnvironment = new(32, 0, 0, ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(slot,
                new(slot, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), 24, []))),
        };

        var run = Emit(WasmTarget.Wasm32, context, new(RootSourceKind.ManagedAddressArgument, 2));

        Assert.Equal([24], run.Addresses.Offsets);
    }

    [Fact]
    public void AVariableCapturedUnderAnotherSlotIsStillReadFromItsLocal()
    {
        var slot = new CapturedSlot(true, 3);
        var context = CreateMethodEmissionContext() with
        {
            FilterEnvironment = new(32, 0, 0, ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(slot,
                new(slot, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), 24, []))),
        };

        var run = Emit(WasmTarget.Wasm32, context, new(RootSourceKind.Local, 3));

        Assert.Equal([LocalGet(21)], run.Code);
        Assert.Empty(run.Addresses.Offsets);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var layouts = new RecordingLayoutProvider();
        var addresses = new MarkingAddresses();
        var anchors = new MarkingAnchors();
        var locals = new FixedLocal(0);

        Assert.Throws<ArgumentNullException>(() => new RootSourceValueEmitter(null!, addresses, anchors, locals));
        Assert.Throws<ArgumentNullException>(() => new RootSourceValueEmitter(layouts, null!, anchors, locals));
        Assert.Throws<ArgumentNullException>(() => new RootSourceValueEmitter(layouts, addresses, null!, locals));
        Assert.Throws<ArgumentNullException>(() => new RootSourceValueEmitter(layouts, addresses, anchors, null!));
    }
}
