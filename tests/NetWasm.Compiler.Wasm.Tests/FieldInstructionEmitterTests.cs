// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;

public sealed class FieldInstructionEmitterTests
{
    [Theory]
    [InlineData(CilOperation.LoadField, 1)]
    [InlineData(CilOperation.StoreField, 2)]
    public void SelectedAggregateProjectionDelegatesWithoutEmittingAnotherTransfer(CilOperation operation, int stackSize)
    {
        var request = CreateRequest(operation, stackSize);
        var projection = new SelectedProjection();

        Emit(CreateEmitter(projections: projection), request);

        Assert.Same(request, projection.Request);
        Assert.Same(GetCodeWriter(request), projection.Writer);
        Assert.Empty(GetCodeBytes(request));
        Assert.Equal(stackSize, request.Stack.Count);
    }

    // The lane planner gives no call result stored whole to a field store an aggregate projection owns; one that did
    // fails the method rather than write the lanes past the projection.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACallResultStoredWholeThroughAProjectionFailsLoudly(bool addressTaken)
    {
        var valueType = CreateValueType();
        var request = CreateRequest(
            CilOperation.StoreField,
            [CliValueKind.ManagedReference, CliValueKind.ValueType],
            new CilOperand.FieldInstance(new FieldInstanceModel(
                CreateField(valueType), CliTypeIdentity.Named(Assembly, "Test", "Owner", false), valueType)),
            CallResultStoredWholeThroughProjection(CreateMethodEmissionContext(), valueType, addressTaken));

        var failure = Assert.Throws<InvalidOperationException>(() => Emit(CreateEmitter(), request));

        Assert.Contains("IL_0000 goes through an aggregate projection", failure.Message);
        Assert.Empty(GetCodeBytes(request));
    }

    private sealed class SelectedProjection : IAddressTakenAggregateProjectionEmitter
    {
        public InstructionEmissionRequest? Request { get; private set; }
        public IWasmInstructionWriter? Writer { get; private set; }
        public bool TryEmit(InstructionEmissionRequest request, IWasmInstructionWriter code)
        {
            Request = request;
            Writer = code;
            return true;
        }
    }

    [Theory]
    [InlineData(CilOperation.LoadField, 1, CliValueKind.I4)]
    [InlineData(CilOperation.LoadFieldAddress, 1, CliValueKind.ManagedAddress)]
    public void LoadOperationProducesExpectedStackType(
        CilOperation operation,
        int inputCount,
        CliValueKind expected)
    {
        var request = CreateRequest(operation, inputCount);

        Emit(CreateEmitter(), request);

        Assert.Equal([expected], request.Stack);
        Assert.NotEmpty(GetCodeBytes(request));
    }

    // A field access whose object an earlier access checked reads it unchecked,
    // unless the proof describes another snapshot of the body.
    [Theory]
    [InlineData(CilOperation.LoadField, 1, false)]
    [InlineData(CilOperation.StoreField, 2, false)]
    [InlineData(CilOperation.LoadField, 1, true)]
    public void AccessSkipsOnlyTheNullCheckAnEarlierAccessProved(CilOperation operation, int stackSize, bool stale)
    {
        var request = WithNonNullProof(CreateRequest(operation, stackSize), stale);
        var writer = (RecordingInstructionWriter)GetCodeWriter(request);

        AsProvider(CreateEmitter()).Commands.Single(command => command.Operation == operation)
            .Emit(request, writer, CreateFunctionIndexResolver());

        Assert.Equal(stale, writer.ToInstructions().Any(instruction => instruction.Opcode == WasmOpcodes.If));
    }

    [Fact]
    public void StoreConsumesReceiverAndValue()
    {
        var request = CreateRequest(CilOperation.StoreField, 2);

        Emit(CreateEmitter(), request);

        Assert.Empty(request.Stack);
        Assert.Contains(WasmOpcodes.I32Store, GetCodeBytes(request));
    }

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.StoreField)]
    public void Memory64ValueFieldsReadTheActualNativePointerLocal(CilOperation operation)
    {
        var fieldType = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var field = CreateField(fieldType);
        var layouts = new FieldLayoutScenario(
            WasmTargetLayout.Wasm64,
            new FieldLayout(0) { Size = 4, Type = fieldType });
        var context = CreateMethodEmissionContext();
        var stack = operation == CilOperation.StoreField
            ? [CliValueKind.NativeInt, CliValueKind.I4]
            : (CliValueKind[])[CliValueKind.NativeInt];
        var request = CreateRequest(
            operation,
            stack,
            new CilOperand.Entity(InstanceFieldKey),
            context);

        Emit(CreateEmitter(new FieldProgram(field, true), layouts), request);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        var nativeLocal = WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            context.StackLocals,
            0,
            CliValueKind.NativeInt,
            WasmTargetLayout.Wasm64);
        var managedAddressLocal = WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            context.StackLocals,
            0,
            CliValueKind.ManagedAddress,
            WasmTargetLayout.Wasm64);
        // A native pointer and a managed address share the slot's i64 local.
        Assert.Equal(managedAddressLocal, nativeLocal);
        Assert.Equal(WasmOpcodes.LocalGet, instructions[0].Opcode);
        Assert.Equal((uint)nativeLocal, instructions[0].Operand.UnsignedValue);
    }

    [Fact]
    public void DoesNotOwnStaticFieldOperations()
    {
        var emitter = CreateEmitter();
        var request = CreateRequest(CilOperation.LoadStaticField, 0);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            Emit(emitter, request));

        Assert.Contains("does not own", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadsAnEntityTypedScalarThroughItsDeclaredStorageType()
    {
        var fieldType = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var field = new FieldDefinitionModel(
            InstanceFieldKey,
            TypeKey,
            "Instance",
            fieldType,
            false);
        var layout = new FieldLayout(0)
        {
            Size = 4,
            Type = fieldType,
        };
        var emitter = CreateEmitter(
            new FieldProgram(field, false),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, layout));
        var request = CreateRequest(
            CilOperation.LoadField,
            [CliValueKind.ManagedReference],
            new CilOperand.Entity(InstanceFieldKey));

        Emit(emitter, request);

        Assert.Equal([CliValueKind.I4], request.Stack);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LoadsPromotedTupleProjectionFromItsScalarLocal(int elementIndex)
    {
        var fieldType = CliTypeIdentity.Primitive("u8", CliValueKind.I8);
        var tuple = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "System", "ValueTuple`2", true),
            [fieldType, fieldType]);
        var field = new FieldDefinitionModel(
            InstanceFieldKey,
            TypeKey,
            elementIndex == 0 ? "Item1" : "Item2",
            fieldType,
            false);
        var plan = new TransientAggregatePromotionPlan(
            ImmutableDictionary<int, CliTypeIdentity>.Empty.Add(7, fieldType),
            ImmutableDictionary<int, TransientAggregateProjection>.Empty.Add(
                0,
                new(7, elementIndex)),
            [],
            []);
        var context = CreateMethodEmissionContext() with
        {
            TransientAggregatePromotions = new(
                plan,
                ImmutableDictionary<int, TransientAggregateScalarLocals>.Empty.Add(
                    7,
                    new(40, 41))),
        };
        var request = CreateRequest(
            CilOperation.LoadField,
            [CliValueKind.ValueType],
            new CilOperand.FieldInstance(new(field, tuple, fieldType)),
            context);

        Emit(CreateEmitter(), request);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal(CliValueKind.I8, Assert.Single(request.Stack));
        Assert.Equal(WasmOpcodes.LocalGet, instructions[0].Opcode);
        Assert.Equal((uint)(40 + elementIndex), instructions[0].Operand.UnsignedValue);
        Assert.DoesNotContain(instructions, instruction =>
            instruction.Opcode is WasmOpcodes.I64Load or WasmOpcodes.I64Store);
    }

    // A field load of a local the method returns in lanes reads the field's lane: the local's address pushed nothing to
    // read through, and the field's value takes the receiver's place on the stack.
    [Fact]
    public void LoadsAFieldOfALocalReturnedInLanesFromItsLane()
    {
        var shape = new StructResultShape(CreateValueType(),
        [
            new StructResultField(0, 4, CliTypeIdentity.Primitive("i4", CliValueKind.I4), CliValueKind.I4),
            new StructResultField(8, 8, CliTypeIdentity.Primitive("i8", CliValueKind.I8), CliValueKind.I8),
        ], 16);
        var locals = StructResultLocals.Sequential(40, [CliValueKind.I4, CliValueKind.I8]);
        var context = CreateMethodEmissionContext() with
        {
            ReturnLanes = new ReturnLanePlan([], [], [], shape, [], ImmutableDictionary<int, int>.Empty,
                ImmutableDictionary<int, int>.Empty.Add(0, 1), []),
            StructResultLocals = locals,
        };
        var fieldType = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
        var request = CreateRequest(
            CilOperation.LoadField,
            [CliValueKind.ManagedReference],
            new CilOperand.FieldInstance(new FieldInstanceModel(CreateField(fieldType), CreateValueType(), fieldType)),
            context);

        Emit(CreateEmitter(), request);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal(CliValueKind.I8, Assert.Single(request.Stack));
        Assert.Equal([WasmOpcodes.LocalGet, WasmOpcodes.LocalSet], instructions.Select(static instruction => instruction.Opcode));
        Assert.Equal((uint)locals.For(shape)[1], instructions[0].Operand.UnsignedValue);
    }

    [Fact]
    public void LoadsAnInstanceValueTypeAtZeroFrameOffsets()
    {
        var valueType = CreateValueType();
        var field = CreateField(valueType);
        var layout = new FieldLayout(0)
        {
            Size = 4,
            Type = valueType,
        };
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                8,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, 0),
                []),
        };
        var emitter = CreateEmitter(
            new FieldProgram(field, false),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, layout));
        var request = CreateRequest(
            CilOperation.LoadField,
            [CliValueKind.ManagedReference],
            new CilOperand.FieldInstance(new FieldInstanceModel(
                field,
                CliTypeIdentity.Named(Assembly, "Test", "Owner", false),
                valueType)),
            context);

        Emit(emitter, request);

        Assert.Equal([CliValueKind.ValueType], request.Stack);
    }

    [Fact]
    public void LoadsAnEntityValueTypeWithFrameAndFieldOffsets()
    {
        var valueType = CreateValueType();
        var field = CreateField(valueType);
        var layout = new FieldLayout(8)
        {
            Size = 4,
            Type = valueType,
        };
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                16,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, 4),
                []),
        };
        var emitter = CreateEmitter(
            new FieldProgram(field, true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, layout));
        var request = CreateRequest(
            CilOperation.LoadField,
            [CliValueKind.ManagedAddress],
            new CilOperand.Entity(InstanceFieldKey),
            context);

        Emit(emitter, request);

        Assert.Equal([CliValueKind.ValueType], request.Stack);
    }

    // A value its consumer reads in place leaves the field's address, after the null check, and copies nothing.
    [Theory]
    [InlineData(0, CliValueKind.ManagedReference)]
    [InlineData(8, CliValueKind.ManagedReference)]
    [InlineData(8, CliValueKind.ManagedAddress)]
    public void AValueReadInPlaceIsItsFieldsAddress(int offset, CliValueKind owner)
    {
        var valueType = CreateValueType();
        var layout = new FieldLayout(offset) { Size = 4, Type = valueType };
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(valueType), true), new FieldLayoutScenario(WasmTargetLayout.Wasm32, layout));
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(0, [], [], [], []) { DirectValueLoadOffsets = [0] },
        };
        var value = CreateRequest(CilOperation.LoadField, [owner], new CilOperand.Entity(InstanceFieldKey), context);
        var address = CreateRequest(CilOperation.LoadFieldAddress, [owner], new CilOperand.Entity(InstanceFieldKey), context);

        Emit(emitter, value);
        Emit(emitter, address);

        Assert.Equal([CliValueKind.ValueType], value.Stack);
        Assert.Equal([CliValueKind.ManagedAddress], address.Stack);
        var code = GetCodeBytes(value);
        Assert.DoesNotContain(WasmOpcodes.Prefixed, code);
        // The same code but for the local it leaves the address in.
        Assert.Equal(GetCodeBytes(address)[..^1], code[..^1]);
    }

    // A value holding a byref, as a span, copies in chunks no wider than its
    // alignment, since code builds it field by field; another 8-byte value aligned
    // to 4 copies as one i64.
    [Theory]
    [InlineData(true, "4:i32,0:i32")]
    [InlineData(false, "0:i64")]
    public void AValueTypeFieldCopiesInChunksSetByWhetherItHoldsAByref(bool holdsByReference, string stores)
    {
        var valueType = CreateValueType();
        var field = CreateField(valueType);
        var layout = new FieldLayout(8)
        {
            Size = 8,
            Type = valueType,
        };
        var context = CreateMethodEmissionContext() with
        {
            InlineSmallBlocks = true,
            CopyDestinationTemporary = 30,
            CopySourceTemporary = 31,
            ValueLayout = new ValueFrameLayout(
                16,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, 4),
                []),
        };
        var emitter = CreateEmitter(
            new FieldProgram(field, true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, layout, 4, holdsByReference));
        var request = CreateRequest(
            CilOperation.LoadField,
            [CliValueKind.ManagedAddress],
            new CilOperand.Entity(InstanceFieldKey),
            context);

        Emit(emitter, request);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal(stores, string.Join(",", instructions
            .Where(instruction => instruction.Opcode is WasmOpcodes.I32Store or WasmOpcodes.I64Store)
            .Select(store => $"{store.Operand.Offset}:{(store.Opcode == WasmOpcodes.I64Store ? "i64" : "i32")}")));
    }

    // A struct field inside a call's result that stays in locals has no address, as the result has none: no null check and
    // no offset.
    [Fact]
    public void TheFieldAddressOfAnAddressThatIsNoneIsNoneToo()
    {
        var request = CreateRequest(CilOperation.LoadFieldAddress, [CliValueKind.ManagedAddress], new CilOperand.Entity(InstanceFieldKey),
            CreateMethodEmissionContext() with { CallResultLanes = CallResultLanePlan.Empty with { Addresses = [0] } });

        Emit(CreateEmitter(), request);

        Assert.Equal([CliValueKind.ManagedAddress], request.Stack);
        Assert.Empty(GetCodeBytes(request));
    }

    [Fact]
    public void FieldAddressLoadSupportsZeroOffsetValueReceivers()
    {
        var fieldType = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var field = CreateField(fieldType);
        var emitter = CreateEmitter(
            new FieldProgram(field, true),
            new FieldLayoutScenario(
                WasmTargetLayout.Wasm32,
                new FieldLayout(0) { Size = 4, Type = fieldType }));
        var request = CreateRequest(
            CilOperation.LoadFieldAddress,
            [CliValueKind.ManagedAddress],
            new CilOperand.FieldInstance(new FieldInstanceModel(
                field,
                CliTypeIdentity.Named(Assembly, "Test", "Owner", true),
                fieldType)));

        Emit(emitter, request);

        Assert.Equal([CliValueKind.ManagedAddress], request.Stack);
    }

    [Fact]
    public void StoresAnEntityTypedScalarThroughItsDeclaredStorageType()
    {
        var fieldType = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var field = CreateField(fieldType);
        var emitter = CreateEmitter(
            new FieldProgram(field, false),
            new FieldLayoutScenario(
                WasmTargetLayout.Wasm32,
                new FieldLayout(0) { Size = 4, Type = fieldType }));
        var request = CreateRequest(
            CilOperation.StoreField,
            [CliValueKind.ManagedReference, CliValueKind.I4],
            new CilOperand.Entity(InstanceFieldKey));

        Emit(emitter, request);

        Assert.Empty(request.Stack);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void StoresAResolvedEnumAsItsScalarStackKind(WasmTarget target)
    {
        var signatureType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "ExternalEnum",
            isValueType: true);
        var resolvedType = signatureType.WithStackStorageType(
            CliTypeIdentity.Primitive("i8", CliValueKind.I8));
        var field = CreateField(signatureType);
        var layouts = new FieldLayoutScenario(
            WasmTargetLayout.For(target),
            new FieldLayout(0) { Size = 8, Type = signatureType });
        var emitter = CreateEmitter(new FieldProgram(field, false), layouts);
        var request = CreateRequest(
            CilOperation.StoreField,
            [CliValueKind.ManagedReference, CliValueKind.I8],
            new CilOperand.FieldInstance(new FieldInstanceModel(
                field,
                CliTypeIdentity.Named(Assembly, "Test", "Owner", false),
                resolvedType)));

        Emit(emitter, request);

        var opcodes = ((RecordingInstructionWriter)GetCodeWriter(request))
            .ToInstructions()
            .Select(instruction => instruction.Opcode)
            .ToArray();
        Assert.Empty(request.Stack);
        Assert.Contains(WasmOpcodes.I64Store, opcodes);
        Assert.DoesNotContain(WasmOpcodes.Prefixed, opcodes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void StoresInstanceValueTypesWithEitherFieldOffset(int offset)
    {
        var valueType = CreateValueType();
        var field = CreateField(valueType);
        var emitter = CreateEmitter(
            new FieldProgram(field, false),
            new FieldLayoutScenario(
                WasmTargetLayout.Wasm32,
                new FieldLayout(offset) { Size = 4, Type = valueType }));
        var request = CreateRequest(
            CilOperation.StoreField,
            [CliValueKind.ManagedReference, CliValueKind.ValueType],
            new CilOperand.FieldInstance(new FieldInstanceModel(
                field,
                CliTypeIdentity.Named(Assembly, "Test", "Owner", false),
                valueType)));

        Emit(emitter, request);

        Assert.Empty(request.Stack);
    }

    public static TheoryData<string, bool> StoredFields() => new()
    {
        { "a reference", true },
        { "a value that holds a reference", true },
        { "a value without references", false },
        { "a scalar", false },
    };

    // For a collector with generations, a field store of a reference, or of a value that holds one, is followed
    // by its record at the object stored into; no other field store is.
    [Theory]
    [MemberData(nameof(StoredFields))]
    public void AStoredReferenceIsRecordedAtItsObjectForACollectorWithGenerations(string stored, bool recorded)
    {
        var fieldType = stored switch
        {
            "a reference" => CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference),
            "a scalar" => CliTypeIdentity.FromStackKind(CliValueKind.I4),
            _ => CreateValueType(),
        };
        var field = CreateField(fieldType);
        var emitter = CreateEmitter(
            new FieldProgram(field, false),
            new FieldLayoutScenario(
                WasmTargetLayout.Wasm32,
                new FieldLayout(8) { Size = 4, Type = fieldType },
                holdsReference: stored == "a value that holds a reference"));
        InstructionEmissionRequest Store() => CreateRequest(
            CilOperation.StoreField,
            [CliValueKind.ManagedReference, fieldType.StackKind],
            new CilOperand.FieldInstance(new FieldInstanceModel(
                field,
                CliTypeIdentity.Named(Assembly, "Test", "Owner", false),
                fieldType)));
        var request = RecordingReferenceWrites(Store());
        var silent = Store();

        Emit(emitter, request);
        Emit(emitter, silent);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        var unrecorded = ((RecordingInstructionWriter)GetCodeWriter(silent)).ToInstructions();
        var record = RecordReferenceWriteImport(request);
        if (!recorded)
        {
            Assert.Equal(unrecorded.Select(instruction => instruction.Opcode), instructions.Select(instruction => instruction.Opcode));
            return;
        }
        // The store as it is for any collector, then the object's local and the call.
        Assert.Equal(unrecorded.Length + 2, instructions.Length);
        Assert.Equal(WasmOpcodes.LocalGet, instructions[^2].Opcode);
        Assert.Equal(instructions.First(instruction => instruction.Opcode == WasmOpcodes.LocalGet).Operand.UnsignedValue,
            instructions[^2].Operand.UnsignedValue);
        Assert.Equal(WasmOpcodes.Call, instructions[^1].Opcode);
        Assert.Equal(record, instructions[^1].Operand.UnsignedValue);
    }

    // A scalar field of a vector value, such as Vector<T>'s ulongs, is the lane
    // its offset names, extracted with the field's width and signedness.
    [Theory]
    [InlineData("f8", 8, 8, WasmSimdOpcodes.F64x2ExtractLane, 1u)]
    [InlineData("u8", 8, 0, WasmSimdOpcodes.I64x2ExtractLane, 0u)]
    [InlineData("f4", 4, 12, WasmSimdOpcodes.F32x4ExtractLane, 3u)]
    [InlineData("i4", 4, 4, WasmSimdOpcodes.I32x4ExtractLane, 1u)]
    [InlineData("i2", 2, 6, WasmSimdOpcodes.I16x8ExtractLaneSigned, 3u)]
    [InlineData("u2", 2, 14, WasmSimdOpcodes.I16x8ExtractLaneUnsigned, 7u)]
    [InlineData("i1", 1, 5, WasmSimdOpcodes.I8x16ExtractLaneSigned, 5u)]
    [InlineData("u1", 1, 15, WasmSimdOpcodes.I8x16ExtractLaneUnsigned, 15u)]
    public void LoadsAScalarFieldOfAVectorValueAsItsLane(string primitive, int size, int offset, uint extract, uint lane)
    {
        var kind = primitive switch
        {
            "f8" => CliValueKind.F8,
            "f4" => CliValueKind.F4,
            "u8" => CliValueKind.I8,
            _ => CliValueKind.I4,
        };
        var fieldType = CliTypeIdentity.Primitive(primitive, kind);
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(fieldType), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(offset) { Size = size, Type = fieldType }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey));

        Emit(emitter, request);

        Assert.Equal([kind], request.Stack);
        Assert.Contains(((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions(), instruction =>
            instruction.Opcode == WasmOpcodes.SimdPrefixed && instruction.Operand.Alignment == extract &&
            instruction.Operand.Offset == lane);
    }

    // No vector declares a field as wide as itself.
    [Fact]
    public void AScalarFieldSpanningTheWholeVectorIsRejected()
    {
        var fieldType = CliTypeIdentity.Primitive("u8", CliValueKind.I8);
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(fieldType), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(0) { Size = 16, Type = fieldType }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey));

        var exception = Assert.Throws<CompilerException>(() => Emit(emitter, request));
        Assert.Contains("spans the whole vector", exception.Message, StringComparison.Ordinal);
    }

    // A vector field at the start of a vector, as Plane's Normal, is the vector
    // itself: its lanes are the vector's low lanes and the rest are undefined.
    [Fact]
    public void AVectorFieldAtTheStartIsTheVectorItself()
    {
        var fieldType = CliTypeIdentity.Named(CoreLib, "System.Numerics", "Vector3", isValueType: true);
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(fieldType), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(0) { Size = 12, Type = fieldType }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey));

        Emit(emitter, request);

        Assert.Equal(CliValueKind.V128, fieldType.StackKind);
        Assert.Equal([CliValueKind.V128], request.Stack);
        Assert.Empty(((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions());
    }

    // A vector field that is neither the vector's start nor an 8-byte upper half has no lowering.
    [Fact]
    public void AVectorFieldAfterTheStartIsRejected()
    {
        var fieldType = CliTypeIdentity.Named(CoreLib, "System.Numerics", "Vector2", isValueType: true);
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(fieldType), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(4) { Size = 8, Type = fieldType }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey));

        var exception = Assert.Throws<CompilerException>(() => Emit(emitter, request));

        Assert.Contains("does not start the vector", exception.Message, StringComparison.Ordinal);
        Assert.Empty(((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions());
    }

    // A struct field of a vector, as Plane's Normal, copies out lane by lane to
    // its temporary; one at the frame's start is the frame itself.
    [Theory]
    [InlineData(0)]
    [InlineData(16)]
    public void AVectorsStructFieldCopiesOutToItsTemporary(int temporary)
    {
        var valueType = CreateValueType();
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                32,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, temporary),
                []),
        };
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(valueType), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(0) { Size = 12, Type = valueType }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey), context);

        Emit(emitter, request);

        var opcodes = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions().Select(static instruction => instruction.Opcode)
            .ToArray();
        Assert.Equal(temporary != 0, opcodes.Contains(WasmOpcodes.I32Add));
        Assert.Equal(3, opcodes.Count(static opcode => opcode == WasmOpcodes.SimdPrefixed));
        Assert.Equal(CliValueKind.ValueType, request.Stack[0]);
    }

    // A vector field of a vector, as Vector128's Vector64 halves, is a v128 in its low lanes: the lower half is the
    // value itself, the upper half moves down in one shuffle, and a vector field anywhere else has no lowering.
    [Theory]
    [InlineData(0, "")]
    [InlineData(8, "shuffle 8 8")]
    public void AVectorsVectorFieldIsItsLowOrUpperHalf(int offset, string expected)
    {
        var half = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector64`1", true),
            [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(half), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(offset) { Size = 8, Type = half }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey));

        Emit(emitter, request);

        var described = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions()
            .Where(static instruction => instruction.Opcode == WasmOpcodes.SimdPrefixed)
            .Select(static instruction => instruction.Operand.Bytes is [(byte)WasmSimdOpcodes.I8x16Shuffle, .. var lanes]
                ? $"shuffle {lanes[0]} {lanes[8]}"
                : "other");
        Assert.Equal(expected, string.Join(',', described));
        Assert.Equal(CliValueKind.V128, request.Stack[0]);
    }

    // A struct field copies out in the widest lanes its offset and size allow:
    // an 8-byte struct at either half as one 64-bit lane, Plane's Normal and an
    // 8-byte struct that starts mid-lane as 32-bit lanes.
    [Theory]
    [InlineData(0, 8, WasmSimdOpcodes.I64x2ExtractLane, new uint[] { 0 }, WasmOpcodes.I64Store)]
    [InlineData(8, 8, WasmSimdOpcodes.I64x2ExtractLane, new uint[] { 1 }, WasmOpcodes.I64Store)]
    [InlineData(4, 8, WasmSimdOpcodes.I32x4ExtractLane, new uint[] { 1, 2 }, WasmOpcodes.I32Store)]
    [InlineData(0, 12, WasmSimdOpcodes.I32x4ExtractLane, new uint[] { 0, 1, 2 }, WasmOpcodes.I32Store)]
    public void AVectorsStructFieldCopiesOutInItsWidestLanes(int offset, int size, uint extract, uint[] lanes, byte store)
    {
        var valueType = CreateValueType();
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                16,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, 0),
                []),
        };
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(valueType), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(offset) { Size = size, Type = valueType }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey), context);

        Emit(emitter, request);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal(lanes, instructions.Where(static instruction => instruction.Opcode == WasmOpcodes.SimdPrefixed)
            .Select(instruction => instruction.Operand.Alignment == extract ? instruction.Operand.Offset : uint.MaxValue));
        Assert.Equal(lanes.Length, instructions.Count(instruction => instruction.Opcode == store));
    }

    // A struct field of a vector, as Plane's Normal, copies out whole 32-bit
    // lanes; every System.Numerics vector is made of them.
    [Theory]
    [InlineData(2, 4)]
    [InlineData(0, 6)]
    public void AVectorsStructFieldOutsideItsLanesIsRejected(int offset, int size)
    {
        var valueType = CreateValueType();
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                8,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, 0),
                []),
        };
        var emitter = CreateEmitter(
            new FieldProgram(CreateField(valueType), true),
            new FieldLayoutScenario(WasmTargetLayout.Wasm32, new FieldLayout(offset) { Size = size, Type = valueType }));
        var request = CreateRequest(CilOperation.LoadField, [CliValueKind.V128], new CilOperand.Entity(InstanceFieldKey), context);

        var exception = Assert.Throws<CompilerException>(() => Emit(emitter, request));
        Assert.Contains("not made of 32-bit lanes", exception.Message, StringComparison.Ordinal);
    }

    private static IInstructionCommandProvider CreateEmitter(
        IFieldRepository? fieldRepository = null,
        ITargetLayout? layouts = null,
        IInstanceFieldLayoutProvider? fields = null,
        IAddressTakenAggregateProjectionEmitter? projections = null)
    {
        var actualLayouts = layouts ?? new RecordingLayoutProvider();
        var program = new FakeProgram();
        var addresses = new AddressInstructionEmitter(actualLayouts);
        return AsProvider(new FieldInstructionEmitter(
            fieldRepository ?? program,
            actualLayouts,
            fields ?? (IInstanceFieldLayoutProvider)actualLayouts,
            (IValueLayoutProvider)actualLayouts,
            new NullDereferenceCheckEmitter(new RecordingImplicitExceptionEmitter(), addresses, new ReceiverNullProver()),
            addresses,
            projections ?? new AddressTakenAggregateProjectionEmitter(actualLayouts),
            new ReferenceWriteBarrierEmitter(WasmRuntimeImports.CreateCatalog(), new ReferenceWriteRecordPolicy((IValueLayoutProvider)actualLayouts))));
    }

    private static IInstructionCommandProvider CreateEmitter(
        FieldProgram program,
        FieldLayoutScenario layouts) =>
        CreateEmitter(program, layouts, layouts);

    private static InstructionEmissionRequest CreateRequest(
        CilOperation operation,
        int inputCount) => CreateRequest(
        operation,
        Enumerable.Repeat(
            operation == CilOperation.StoreField
                ? CliValueKind.I4
                : CliValueKind.ManagedReference,
            inputCount)
            .Select((type, index) => operation == CilOperation.StoreField && index == 0
                ? CliValueKind.ManagedReference
                : type)
            .ToArray(),
        new CilOperand.Entity(InstanceFieldKey));

    private static InstructionEmissionRequest CreateRequest(
        CilOperation operation,
        IEnumerable<CliValueKind> stack,
        CilOperand operand,
        MethodEmissionContext? context = null)
    {
        return CreateInstructionRequest(
            operation,
            stack,
            operand,
            context);
    }

    private static void Emit(
        IInstructionCommandProvider provider,
        InstructionEmissionRequest request)
    {
        var command = provider.Commands.SingleOrDefault(candidate =>
            candidate.Operation == request.Instruction.Operation) ??
            throw new InvalidOperationException(
                $"{provider.GetType().Name} does not own " +
                $"'{request.Instruction.Operation}'.");
        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());
    }

    private static IInstructionCommandProvider AsProvider(
        IInstructionCommandProvider provider) => provider;

    private static CliTypeIdentity CreateValueType() => CliTypeIdentity.Named(
        Assembly,
        "Test",
        "Value",
        isValueType: true,
        CliValueKind.ValueType);

    private static FieldDefinitionModel CreateField(CliTypeIdentity fieldType) =>
        new(InstanceFieldKey, TypeKey, "Instance", fieldType, false);

    private sealed class FieldProgram(
        FieldDefinitionModel field,
        bool declaringTypeIsValueType) : ITypeRepository, IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => field;

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(
            key,
            "Test",
            "Owner",
            declaringTypeIsValueType,
            [],
            []);
    }

    // A value-type field's alignment caps its copy chunks only where it holds a byref.
    private sealed class FieldLayoutScenario(
        WasmTargetLayout target,
        FieldLayout layout,
        int alignment = 16,
        bool holdsByReference = false,
        bool holdsReference = false) : ITargetLayout, IInstanceFieldLayoutProvider, IValueLayoutProvider
    {
        public WasmTargetLayout Target { get; } = target;

        public ValueLayout GetValueLayout(CliTypeIdentity type) => new(type, layout.Size, alignment, holdsReference ? [0] : [])
        {
            ByReferenceOffsets = holdsByReference ? [0] : [],
        };

        public FieldLayout GetFieldLayout(FieldInstanceModel field) => layout;

        public FieldLayout GetFieldLayout(EntityKey field) => layout;
    }

    private sealed class RecordingImplicitExceptionEmitter : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }
}
