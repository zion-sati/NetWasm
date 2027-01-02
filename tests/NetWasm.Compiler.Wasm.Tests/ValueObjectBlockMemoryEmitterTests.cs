// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Encoding;

using NetWasm.Compiler.Wasm.Emission.Planning;

using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;

public sealed class ValueObjectBlockMemoryEmitterTests
{
    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreObject)]
    public void SelectedProjectionOwnsTheObjectTransfer(CilOperation operation)
    {
        var request = CreateRequest(operation, operation == CilOperation.LoadObject
            ? [CliValueKind.ManagedAddress] : [CliValueKind.ManagedAddress, CliValueKind.I4]);
        var originalStack = request.Stack.ToArray();
        var projection = new SelectedProjection();

        Emit((IInstructionCommandProvider)CreateEmitter(projections: projection), request);

        Assert.Same(request, projection.Request);
        Assert.Same(GetCodeWriter(request), projection.Writer);
        Assert.Empty(GetCodeBytes(request));
        Assert.Equal(originalStack, request.Stack);
    }

    // The lane planner gives no call result stored whole to a stobj an aggregate projection owns; one that did fails the
    // method rather than write the lanes past the projection.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACallResultStoredWholeThroughAProjectionFailsLoudly(bool addressTaken)
    {
        var valueType = CliTypeIdentity.Named(Assembly, "Test", "Value", isValueType: true, CliValueKind.ValueType);
        var request = CreateRequest(
            CilOperation.StoreObject,
            [CliValueKind.ManagedAddress, CliValueKind.ValueType],
            new CilOperand.TypeIdentity(valueType),
            CallResultStoredWholeThroughProjection(CreateMethodEmissionContext(), valueType, addressTaken));

        var failure = Assert.Throws<InvalidOperationException>(() =>
            Emit((IInstructionCommandProvider)CreateEmitter(), request));

        Assert.Contains("IL_0000 goes through an aggregate projection", failure.Message);
        Assert.Empty(GetCodeBytes(request));
    }

    private sealed class SelectedProjection : IAddressTakenAggregateProjectionEmitter
    {
        public InstructionEmissionRequest? Request { get; private set; }
        public NetWasm.Compiler.Wasm.Encoding.IWasmInstructionWriter? Writer { get; private set; }
        public bool TryEmit(InstructionEmissionRequest request, NetWasm.Compiler.Wasm.Encoding.IWasmInstructionWriter code)
        {
            Request = request;
            Writer = code;
            return true;
        }
    }

    [Fact]
    public void OwnsCompleteValueObjectBlockMemoryInstructionFamily()
    {
        var emitter = CreateEmitter();

        var expected = (CilOperation[])
        [
            CilOperation.InitializeObject,
            CilOperation.SizeOf,
            CilOperation.LocalAllocate,
            CilOperation.CopyBlock,
            CilOperation.InitializeBlock,
            CilOperation.DefaultValue,
            CilOperation.LoadObject,
            CilOperation.StoreObject,
            CilOperation.CopyObject,
        ];

        Assert.Equal(expected, emitter.Commands.Select(command => command.Operation));
    }

    [Fact]
    public void InitializeObjectClearsTheValueAtItsStackAddress()
    {
        var request = CreateRequest(
            CilOperation.InitializeObject,
            [CliValueKind.ManagedAddress],
            new CilOperand.TypeIdentity(ValueType()));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Empty(request.Stack);
        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.DoesNotContain(instructions, IsMemoryFill);
        Assert.Contains(instructions, instruction => instruction.Opcode == WasmOpcodes.I32Store);
    }

    // Stores zero up to 64 bytes, and 256 where small blocks are inlined.
    [Theory]
    [InlineData(64, false, 0)]
    [InlineData(80, false, 1)]
    [InlineData(80, true, 0)]
    [InlineData(256, true, 0)]
    [InlineData(272, true, 1)]
    public void InitializeObjectAndDefaultFillLargeValues(int size, bool inlines, int fills)
    {
        var initialize = CreateRequest(
            CilOperation.InitializeObject,
            [CliValueKind.ManagedAddress],
            new CilOperand.TypeIdentity(ValueType()));
        var defaultValue = CreateRequest(
            CilOperation.DefaultValue,
            [],
            new CilOperand.TypeIdentity(ValueType()),
            CreateMethodEmissionContext() with
            {
                ValueLayout = new ValueFrameLayout(
                    280,
                    [],
                    [],
                    ImmutableDictionary<int, int>.Empty.Add(0, 8),
                    []),
            });
        var emitter = (IInstructionCommandProvider)CreateEmitter(valueSize: size);

        foreach (var created in new[] { initialize, defaultValue })
        {
            var request = created with { Target = created.Target with { InlineSmallBlockOperations = inlines } };
            RegisterInstructionWriter(request, (RecordingInstructionWriter)GetCodeWriter(created));
            Emit(emitter, request);
            var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
            Assert.Equal(fills, instructions.Count(IsMemoryFill));
            Assert.Equal(fills == 0 ? size / 16 : 0, instructions.Count(static instruction =>
                instruction is { Opcode: WasmOpcodes.SimdPrefixed, Operand.Alignment: WasmSimdOpcodes.V128Store }));
        }
    }

    private static bool IsMemoryFill(WasmInstruction instruction) =>
        instruction.Opcode == WasmOpcodes.Prefixed &&
        instruction.Operand == WasmInstructionOperand.PrefixedPair(WasmOpcodes.MemoryFill, 0);

    public static TheoryData<CilOperation, string, bool> StoresThroughAnAddress() => new()
    {
        { CilOperation.StoreObject, "a reference", true },
        { CilOperation.StoreObject, "a value that holds a reference", true },
        { CilOperation.StoreObject, "a value without references", false },
        { CilOperation.StoreObject, "a scalar", false },
        { CilOperation.CopyObject, "a value that holds a reference", true },
        { CilOperation.CopyObject, "a value without references", false },
    };

    // For a collector with generations, a store through an address of a reference, or of a value that holds
    // one, is followed by its record at that address; no other store through an address is.
    [Theory]
    [MemberData(nameof(StoresThroughAnAddress))]
    public void AStoredReferenceIsRecordedAtItsAddressForACollectorWithGenerations(
        CilOperation operation, string stored, bool recorded)
    {
        var type = stored switch
        {
            "a reference" => CliTypeIdentity.Named(new("Tests"), "Tests", "Reference", isValueType: false),
            "a scalar" => CliTypeIdentity.FromStackKind(CliValueKind.I4),
            _ => ValueType(),
        };
        var emitter = (IInstructionCommandProvider)CreateEmitter(
            valuesHoldReferences: stored == "a value that holds a reference");
        var source = operation == CilOperation.CopyObject ? CliValueKind.ManagedAddress : type.StackKind;
        InstructionEmissionRequest Store() => CreateRequest(
            operation, [CliValueKind.ManagedAddress, source], new CilOperand.TypeIdentity(type), CreateMethodEmissionContext(4));
        var request = RecordingReferenceWrites(Store());
        var silent = Store();

        Emit(emitter, request);
        Emit(emitter, silent);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        var unrecorded = ((RecordingInstructionWriter)GetCodeWriter(silent)).ToInstructions();
        Assert.Empty(request.Stack);
        Assert.Equal(unrecorded.Length + (recorded ? 2 : 0), instructions.Length);
        // The destination's local is the first the store reads.
        Assert.Equal(recorded, EndsWithRecordAt(request, instructions, instructions[0].Operand.UnsignedValue));
    }

    [Fact]
    public void InitializeAndCopyBlocksConsumeThreeOperands()
    {
        var emitter = CreateEmitter();
        var copy = CreateRequest(
            CilOperation.CopyBlock,
            [
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.I4,
            ]);
        var initialize = CreateRequest(
            CilOperation.InitializeBlock,
            [
                CliValueKind.ManagedAddress,
                CliValueKind.I4,
                CliValueKind.I4,
            ]);

        Emit((IInstructionCommandProvider)emitter, copy);
        Emit((IInstructionCommandProvider)emitter, initialize);

        Assert.Empty(copy.Stack);
        Assert.Empty(initialize.Stack);
        Assert.Contains(WasmOpcodes.Prefixed, EmitterTestSupport.GetCodeBytes(copy));
        Assert.Contains(WasmOpcodes.Prefixed, EmitterTestSupport.GetCodeBytes(initialize));
    }

    [Fact]
    public void LocalAllocationReturnsTargetNativeInteger()
    {
        var request = CreateRequest(
            CilOperation.LocalAllocate,
            [CliValueKind.I4]);

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.Contains(WasmOpcodes.Call, GetCodeBytes(request));
    }

    [Fact]
    public void Memory64LocalAllocationPreservesNativeSizeForTheRuntimeImport()
    {
        var request = CreateRequest(
            CilOperation.LocalAllocate,
            [CliValueKind.NativeInt]);

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64), request);

        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.DoesNotContain(WasmOpcodes.I32WrapI64, GetCodeBytes(request));
    }

    [Fact]
    public void Memory64LocalAllocationExtendsI4SizeForTheRuntimeImport()
    {
        var request = CreateRequest(
            CilOperation.LocalAllocate,
            [CliValueKind.I4]);

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64), request);

        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.Contains(WasmOpcodes.I64ExtendI32Unsigned, GetCodeBytes(request));
    }

    // Under localsinit the block is zeroed with a fill of the requested size, widened like the allocation's.
    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.NativeInt, false)]
    public void Memory64ZeroedLocalAllocationFillsTheRequestedSize(CliValueKind size, bool widens)
    {
        var allocation = CreateRequest(CilOperation.LocalAllocate, [size]);
        var request = allocation with { Header = allocation.Header with { InitializesLocals = true } };
        RegisterInstructionWriter(request, (RecordingInstructionWriter)GetCodeWriter(allocation));

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64), request);

        var code = GetCodeBytes(request);
        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.Contains(WasmOpcodes.I64EqualZero, code);
        Assert.Equal(widens ? 2 : 0, code.Count(value => value == WasmOpcodes.I64ExtendI32Unsigned));
    }

    // A block of the frame is the frame's address, zeroed under localsinit by stores where the target inlines small blocks.
    [Theory]
    [InlineData(WasmTarget.Wasm32, false, false, 12, 0, 0)]
    [InlineData(WasmTarget.Wasm32, true, false, 12, 1, 0)]
    [InlineData(WasmTarget.Wasm32, true, true, 12, 0, 2)]
    [InlineData(WasmTarget.Wasm64, true, true, 12, 0, 2)]
    [InlineData(WasmTarget.Wasm64, true, true, 500, 1, 0)]
    [InlineData(WasmTarget.Wasm32, true, true, 128, 0, 0)]
    public void AFixedStackBlockIsAnAddressInTheFrame(WasmTarget target, bool zeroed, bool inlines, int size, int fills, int stores)
    {
        var context = CreateMethodEmissionContext();
        var allocation = CreateRequest(CilOperation.LocalAllocate, [CliValueKind.NativeInt], context: context with
        {
            ValueLayout = context.ValueLayout with
            {
                Size = 528,
                FixedStackBlocks = ImmutableDictionary<int, FixedStackBlock>.Empty.Add(0, new(16, size)),
            },
        });
        var request = allocation with
        {
            Header = allocation.Header with { InitializesLocals = zeroed },
            Target = allocation.Target with { InlineSmallBlockOperations = inlines },
        };
        RegisterInstructionWriter(request, (RecordingInstructionWriter)GetCodeWriter(allocation));

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.For(target)), request);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.DoesNotContain(instructions, static instruction => instruction.Opcode == WasmOpcodes.Call);
        Assert.Equal(16, instructions[1].Operand.SignedValue + instructions[1].Operand.Signed64Value);
        Assert.Equal(fills, instructions.Count(IsMemoryFill));
        Assert.Equal(stores, instructions.Count(static instruction => instruction.Opcode is WasmOpcodes.I64Store or WasmOpcodes.I32Store));
    }

    // A scalar default is the zero of its own Wasm type: i64 for a long, and for a native integer on wasm64; f32 and
    // f64 for float and double. An i32 zero there failed validation.
    [Theory]
    [InlineData(CliValueKind.I4, false, WasmOpcodes.I32Constant)]
    [InlineData(CliValueKind.I8, false, WasmOpcodes.I64Constant)]
    [InlineData(CliValueKind.I8, true, WasmOpcodes.I64Constant)]
    [InlineData(CliValueKind.NativeInt, false, WasmOpcodes.I32Constant)]
    [InlineData(CliValueKind.NativeInt, true, WasmOpcodes.I64Constant)]
    [InlineData(CliValueKind.F4, false, WasmOpcodes.F32Constant)]
    [InlineData(CliValueKind.F8, true, WasmOpcodes.F64Constant)]
    public void ScalarDefaultUsesTheZeroOfItsWasmType(CliValueKind kind, bool memory64, byte opcode)
    {
        var request = CreateRequest(
            CilOperation.DefaultValue,
            [],
            new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(kind)));

        Emit((IInstructionCommandProvider)CreateEmitter(memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32),
            request);

        Assert.Equal([kind], request.Stack);
        Assert.Equal(opcode, GetCodeBytes(request)[0]);
    }

    [Fact]
    public void Wasm32ReferenceDefaultUsesAnI32Constant()
    {
        var request = CreateRequest(
            CilOperation.DefaultValue,
            [],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.Equal(WasmOpcodes.I32Constant, GetCodeBytes(request)[0]);
    }

    [Fact]
    public void Wasm32AddressDefaultUsesAnI32Constant()
    {
        var request = CreateRequest(
            CilOperation.DefaultValue,
            [],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.ManagedAddress)));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Equal([CliValueKind.ManagedAddress], request.Stack);
        Assert.Equal(WasmOpcodes.I32Constant, GetCodeBytes(request)[0]);
    }

    // Where the target inlines small blocks, cpblk and initblk run the
    // small-block cascade, which a constant length folds to its inline
    // chunks, and still fall back to memory.copy and memory.fill past 128
    // bytes; elsewhere they are those instructions alone.
    [Theory]
    [InlineData(CilOperation.CopyBlock, false)]
    [InlineData(CilOperation.CopyBlock, true)]
    [InlineData(CilOperation.InitializeBlock, false)]
    [InlineData(CilOperation.InitializeBlock, true)]
    public void BlocksRunTheSmallBlockCascadeWhereTheTargetInlinesSmallBlocks(CilOperation operation, bool memory64)
    {
        CliValueKind[] stack = operation == CilOperation.CopyBlock
            ? [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I4]
            : [CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4];
        var request = CreateRequest(operation, stack);
        var inlining = CreateRequest(operation, stack);
        var inlined = inlining with { Target = inlining.Target with { InlineSmallBlockOperations = true } };
        RegisterInstructionWriter(inlined, new RecordingInstructionWriter());
        var emitter = (IInstructionCommandProvider)CreateEmitter(memory64 ? WasmTargetLayout.Wasm64 : null);

        Emit(emitter, request);
        Emit(emitter, inlined);

        var bulk = operation == CilOperation.CopyBlock
            ? WasmInstructionOperand.PrefixedTriple(WasmOpcodes.MemoryCopy, 0, 0)
            : WasmInstructionOperand.PrefixedPair(WasmOpcodes.MemoryFill, 0);
        var plain = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        var cascade = ((RecordingInstructionWriter)GetCodeWriter(inlined)).ToInstructions();
        Assert.Single(plain, instruction => instruction.Operand == bulk);
        Assert.DoesNotContain(plain, instruction => instruction.Opcode is WasmOpcodes.If or WasmOpcodes.SimdPrefixed);
        Assert.Single(cascade, instruction => instruction.Operand == bulk);
        Assert.Contains(cascade, instruction => instruction.Opcode == WasmOpcodes.If);
        Assert.Contains(cascade, instruction => instruction.Opcode == WasmOpcodes.SimdPrefixed);
        Assert.Empty(inlined.Stack);
    }

    [Fact]
    public void Memory64BlockLengthWidensI32()
    {
        var request = CreateRequest(
            CilOperation.CopyBlock,
            [
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.I4,
            ]);

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64), request);

        Assert.Contains(WasmOpcodes.I64ExtendI32Unsigned, GetCodeBytes(request));
    }

    [Fact]
    public void SizeOfPushesTheResolvedValueLayoutSize()
    {
        var request = CreateRequest(
            CilOperation.SizeOf,
            [],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.I4)));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Equal([CliValueKind.I4], request.Stack);
        Assert.Contains(WasmOpcodes.I32Constant, GetCodeBytes(request));
    }

    [Fact]
    public void CopyObjectConsumesSourceAndDestinationAddresses()
    {
        var request = CreateRequest(
            CilOperation.CopyObject,
            [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.I4)));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Empty(request.Stack);
        Assert.Contains(WasmOpcodes.Prefixed, GetCodeBytes(request));
    }

    [Fact]
    public void Memory64ReferenceDefaultUsesAnI64Constant()
    {
        var request = CreateRequest(
            CilOperation.DefaultValue,
            [],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)));

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64), request);

        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.Equal(WasmOpcodes.I64Constant, GetCodeBytes(request)[0]);
    }

    [Fact]
    public void Memory64AddressDefaultUsesAnI64Constant()
    {
        var request = CreateRequest(
            CilOperation.DefaultValue,
            [],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.ManagedAddress)));

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64), request);

        Assert.Equal([CliValueKind.ManagedAddress], request.Stack);
        Assert.Equal(WasmOpcodes.I64Constant, GetCodeBytes(request)[0]);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, 0)]
    [InlineData(WasmTarget.Wasm32, 4)]
    [InlineData(WasmTarget.Wasm64, 4)]
    public void ValueDefaultUsesItsPlannedTemporaryAddress(
        WasmTarget target,
        int offset)
    {
        var valueType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "Value",
            isValueType: true,
            CliValueKind.ValueType);
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                16,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, offset),
                []),
        };
        var request = CreateRequest(
            CilOperation.DefaultValue,
            [],
            new CilOperand.TypeIdentity(valueType),
            context);

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.For(target)), request);

        Assert.Equal([CliValueKind.ValueType], request.Stack);
        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.DoesNotContain(instructions, IsMemoryFill);
        Assert.Contains(instructions, instruction => instruction.Opcode == WasmOpcodes.I32Store);
    }

    [Fact]
    public void LoadObjectCopiesAValueThroughItsTemporaryFrameAddress()
    {
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                16,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, 8),
                []),
        };
        var request = CreateRequest(
            CilOperation.LoadObject,
            [CliValueKind.ManagedAddress],
            new CilOperand.TypeIdentity(ValueType()),
            context);

        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64), request);

        Assert.Equal([CliValueKind.ValueType], request.Stack);
        Assert.Contains(WasmOpcodes.Prefixed, GetCodeBytes(request));
    }

    // An ldobj that its adjacent consumer copies by value passes on its source
    // address and copies nothing itself.
    [Fact]
    public void DirectLoadObjectPassesItsSourceAddressToTheConsumer()
    {
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(16, [], [], ImmutableDictionary<int, int>.Empty, [])
            {
                DirectValueLoadOffsets = [0],
            },
        };
        var request = CreateRequest(
            CilOperation.LoadObject,
            [CliValueKind.ManagedAddress],
            new CilOperand.TypeIdentity(ValueType()),
            context);

        var exceptions = new RecordingExceptions();
        Emit((IInstructionCommandProvider)CreateEmitter(WasmTargetLayout.Wasm64, exceptions: exceptions), request);

        // Nothing proved the address non-null, so it is checked, and then passed on.
        Assert.Equal([CliValueKind.ValueType], request.Stack);
        Assert.Equal([ManagedExceptionKind.NullReference], exceptions.Kinds);
        Assert.Equal(
            [WasmOpcodes.LocalGet, WasmOpcodes.LocalSet],
            ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions().TakeLast(2).Select(instruction => instruction.Opcode));
    }

    [Fact]
    public void LoadObjectUsesTypedMemoryLoadForScalarValues()
    {
        var request = CreateRequest(
            CilOperation.LoadObject,
            [CliValueKind.ManagedAddress],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.I4)));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Equal([CliValueKind.I4], request.Stack);
        Assert.Contains(WasmOpcodes.I32Load, GetCodeBytes(request));
    }

    [Fact]
    public void StoreObjectCopiesAValueThroughManagedMemory()
    {
        var request = CreateRequest(
            CilOperation.StoreObject,
            [CliValueKind.ManagedAddress, CliValueKind.ValueType],
            new CilOperand.TypeIdentity(ValueType()));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Empty(request.Stack);
        Assert.Contains(WasmOpcodes.Prefixed, GetCodeBytes(request));
    }

    // The fields go to the address one by one, after its null check, and nothing of the value's own memory is read.
    [Fact]
    public void StoreObjectOfACallsResultInLocalsStoresItsFields()
    {
        var type = ValueType();
        var request = CreateRequest(CilOperation.StoreObject, [CliValueKind.ManagedAddress, CliValueKind.ValueType],
            new CilOperand.TypeIdentity(type), CallResultStoredWhole(CreateMethodEmissionContext(4), type));
        var exceptions = new RecordingExceptions();

        Emit((IInstructionCommandProvider)CreateEmitter(exceptions: exceptions), request);

        var written = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Empty(request.Stack);
        Assert.Equal([ManagedExceptionKind.NullReference], exceptions.Kinds);
        Assert.Equal([WasmOpcodes.LocalGet, WasmOpcodes.LocalGet, WasmOpcodes.I32Store], written.TakeLast(3).Select(static step => step.Opcode));
        Assert.Equal(7u, written[^2].Operand.UnsignedValue);
        Assert.DoesNotContain(written, static step => step.Opcode == WasmOpcodes.Prefixed);
    }

    [Fact]
    public void StoreObjectUsesTypedMemoryStoreForScalarValues()
    {
        var request = CreateRequest(
            CilOperation.StoreObject,
            [CliValueKind.ManagedAddress, CliValueKind.I4],
            new CilOperand.TypeIdentity(
                CliTypeIdentity.FromStackKind(CliValueKind.I4)));

        Emit((IInstructionCommandProvider)CreateEmitter(), request);

        Assert.Empty(request.Stack);
        Assert.Contains(WasmOpcodes.I32Store, GetCodeBytes(request));
    }

    private static CliTypeIdentity ValueType() => CliTypeIdentity.Named(
        Assembly,
        "Test",
        "Value",
        isValueType: true,
        CliValueKind.ValueType);

    private static void Emit<TProvider>(
        TProvider provider,
        InstructionEmissionRequest request)
        where TProvider : IInstructionCommandProvider
    {
        var command = provider.Commands.Single(candidate =>
            candidate.Operation == request.Instruction.Operation);
        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());
    }

    private static ValueObjectBlockMemoryEmitter CreateEmitter(
        WasmTargetLayout? target = null,
        IAddressTakenAggregateProjectionEmitter? projections = null,
        int valueSize = 4,
        bool valuesHoldReferences = false,
        RecordingExceptions? exceptions = null)
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider(target, valueSize, valuesHoldReferences);
        return new ValueObjectBlockMemoryEmitter(layouts, layouts, CreateTypeOperands(program),
            new RuntimeValueFrameAllocator(new AddressInstructionEmitter(layouts), WasmRuntimeImports.CreateCatalog()),
            projections ?? new AddressTakenAggregateProjectionEmitter(layouts),
            new ReferenceWriteBarrierEmitter(WasmRuntimeImports.CreateCatalog(), new ReferenceWriteRecordPolicy(layouts)),
            new NullDereferenceCheckEmitter(exceptions ?? new RecordingExceptions(), new AddressInstructionEmitter(layouts), new ReceiverNullProver()));
    }

    private static InstructionEmissionRequest CreateRequest(
        CilOperation operation,
        IEnumerable<CliValueKind> stack,
        CilOperand? operand = null,
        MethodEmissionContext? context = null)
    {
        return CreateInstructionRequest(
            operation,
            stack,
            operand,
            context,
            maxStack: 4);
    }

    private sealed class RecordingExceptions : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }
}
