// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.ExpressionIntrinsicEmissionFixture;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class DelegateDynamicInvokeIntrinsicEmitterTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void RejectsContradictoryContractsBeforePublishingRoots(int defect)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var result = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        if (defect == 4)
        {
            var nullable = CliTypeIdentity.GenericInstantiation(
                Type("Nullable`1", valueType: true),
                [result]);
            fixture.NullableTypes.Add(nullable, result);
            result = nullable;
        }
        var descriptor = TypedMethod(
            "Invoke",
            result,
            Type("Callback"),
            isStatic: false,
            parameters: defect == 2
                ? [CliTypeIdentity.FromStackKind(CliValueKind.Void)]
                : defect == 5
                    ? [CliTypeIdentity.Primitive(
                        "byref-without-element",
                        CliValueKind.ManagedAddress)]
                : []);
        var support = Support();
        if (defect == 3)
        {
            support = support with
            {
                ArgumentTarget = Method(
                    "InvalidArgument",
                    CliValueKind.ManagedReference,
                    isStatic: false),
            };
        }
        var methods = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(
            defect == 1 ? "contradictory-key" : descriptor.CanonicalName,
            descriptor);
        support = support with { Methods = methods };
        var members = MemberExecutionPlan.Empty with { DelegateInvocation = support };
        var factory = Method(
            "InvokeDelegate",
            defect == 0 ? CliValueKind.I4 : CliValueKind.ManagedReference,
            isStatic: true,
            parameters:
            [
                CliValueKind.ManagedReference,
                CliValueKind.ManagedReference,
                CliValueKind.ManagedReference,
            ]);
        var request = fixture.Request(
            RuntimeIntrinsic.DelegateDynamicInvoke,
            factory,
            members: members);

        var error = Assert.Throws<CompilerException>(() =>
            Create(fixture).Emit(request, fixture.Writer));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
        Assert.Equal(0, fixture.RootCount);
        Assert.Empty(fixture.Code);
    }

    [Fact]
    public void RejectsMissingCompilerPlanBeforePublishingRoots()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var request = fixture.Request(RuntimeIntrinsic.DelegateDynamicInvoke);

        var error = Assert.Throws<CompilerException>(() =>
            Create(fixture).Emit(request, fixture.Writer));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
        Assert.Equal(0, fixture.RootCount);
        Assert.Empty(fixture.Code);
    }

    public static TheoryData<bool, CliValueKind> Results
    {
        get
        {
            var data = new TheoryData<bool, CliValueKind>();
            foreach (var memory64 in new[] { false, true })
                foreach (var kind in new[] { CliValueKind.I4, CliValueKind.I8, CliValueKind.F4, CliValueKind.F8,
                    CliValueKind.NativeInt, CliValueKind.V128 })
                    data.Add(memory64, kind);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Results))]
    public void KeepsAResultInTheTemporaryOfItsKindUntilItsBoxTakesIt(bool memory64, CliValueKind kind)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64);
        var request = InvokeRequest(fixture, CliTypeIdentity.FromStackKind(kind));

        Create(fixture).Emit(request, fixture.Writer);

        var context = request.Instruction.Context;
        var temporary = kind switch
        {
            CliValueKind.I4 or CliValueKind.F4 => context.NumericTemporaryI4,
            CliValueKind.NativeInt when !memory64 => context.NumericTemporaryI4,
            CliValueKind.V128 => context.VectorScratch.Value,
            _ => context.NumericTemporaryI8,
        };
        int[] temporaries = [context.NumericTemporaryI4, context.NumericTemporaryI8, context.VectorScratch.Value];
        Assert.Equal(3, temporaries.Distinct().Count());
        Assert.Equal([temporary], Used(WasmOpcodes.LocalSet));
        Assert.Equal([temporary], Used(WasmOpcodes.LocalGet));

        int[] Used(byte opcode) =>
            [.. fixture.Code.Where(instruction => instruction.Opcode == opcode)
                .Select(instruction => (int)instruction.Operand!.UnsignedValue)
                .Where(local => temporaries.Contains(local))];
    }

    // Each argument is checked and, when null, given a box before the call; the call then takes it as its parameter is
    // declared: an object as it is, a number loaded from its box, a struct by its box's payload, and a by-reference
    // parameter by the array's slot (an object) or the box's payload (a value).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PassesEachArgumentAsItsParameterIsDeclared(bool memory64)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64);
        var number = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var structure = Type("Pair", valueType: true);
        var barrier = new RecordingWriteBarrier();
        var request = InvokeRequest(fixture, CliTypeIdentity.FromStackKind(CliValueKind.Void),
            Type(), number, structure, CliTypeIdentity.ManagedByReference(Type()), CliTypeIdentity.ManagedByReference(number));

        var recorded = new RecordingArguments();
        Create(fixture, barrier, recorded).Emit(request, fixture.Writer);

        var expected = new EmitterTestSupport.RecordingInstructionWriter();
        var addresses = new AddressInstructionEmitter(fixture.Layouts);
        var temporary = request.Instruction.Context.ObjectTemporary;
        var arguments = request.Local(2, CliValueKind.ManagedReference);
        expected.Write(Local(WasmOpcodes.LocalGet, request.Local(1, CliValueKind.ManagedReference)));
        Reference(0);
        Reference(1);
        expected.Write(Local(WasmOpcodes.LocalSet, temporary));
        expected.Write(RecordingArguments.Loaded);
        Reference(2);
        Payload(structure);
        Slot(3);
        Reference(4);
        Payload(number);
        expected.Write(Local(WasmOpcodes.Call, InvokeHelper));
        var code = fixture.Code;
        var call = code.IndexOf(Local(WasmOpcodes.Call, InvokeHelper));
        var passed = expected.ToInstructions();
        Assert.Equal(passed.AsEnumerable(), code.Skip(call + 1 - passed.Length).Take(passed.Length));

        Assert.Equal([number, structure], recorded.Checked);
        Assert.Equal(
            ["ThrowDynamicInvokeParameterCount", "ThrowDynamicInvokeParameterCount", "ThrowDynamicInvokeArgument",
                "ThrowDynamicInvokeArgument", "ThrowDynamicInvokeArgument", "ThrowTargetInvocation"],
            fixture.Functions.Methods.Select(method => method.Definition.Name).Where(name => name != "ThrowDynamicInvokeUnsupported"));
        var allocate = Local(WasmOpcodes.Call, fixture.Imports.Resolve(RuntimeImportSymbol.Allocate));
        Assert.Equal(3, code.Count(instruction => instruction == allocate));
        // The array takes the box of the number, the struct and the number passed by reference.
        Assert.Equal([1, 2, 4], barrier.Addresses.Select(address => Array.FindIndex([.. Enumerable.Range(0, 5)],
            index => SlotAddress(index).SequenceEqual(address))));
        // The target writes into a box of its own, which takes the place of the caller's before the call.
        var clone = Assert.Single(Enumerable.Range(0, code.Length), index => code[index] == Local(WasmOpcodes.Call, fixture.Imports.Resolve(RuntimeImportSymbol.BoxedValueClone)));
        Assert.True(clone < call);
        Assert.Equal([Local(WasmOpcodes.LocalGet, temporary), code[clone], Local(WasmOpcodes.LocalSet, temporary)], code.Skip(clone - 1).Take(3));
        // After it the array itself stands for what went by value.
        var marks = new EmitterTestSupport.RecordingInstructionWriter();
        foreach (var index in (int[])[1, 2])
        {
            foreach (var instruction in SlotAddress(index)) marks.Write(instruction);
            marks.Write(Local(WasmOpcodes.LocalGet, arguments));
            ManagedMemoryEmitter.EmitStoreBySize(marks, fixture.Target, 0, fixture.Target.ObjectReferenceSize);
        }
        var marked = marks.ToInstructions();
        Assert.Contains(Enumerable.Range(call, code.Length - call), index => code.Skip(index).Take(marked.Length).SequenceEqual(marked));
        // A reference that went by value cannot change, so nothing is written for it.
        var mark = marked[^2..];
        Assert.Equal(2, Enumerable.Range(call, code.Length - call).Count(index => code.Skip(index).Take(mark.Length).SequenceEqual(mark)));
        var result = code.LastIndexOf(Local(WasmOpcodes.LocalSet, request.Local(0, CliValueKind.ManagedReference)),
            code.Length - 1, code.Length - call);
        Assert.True(result > call);

        void Slot(int index)
        {
            foreach (var instruction in SlotAddress(index)) expected.Write(instruction);
        }

        void Reference(int index)
        {
            Slot(index);
            ManagedMemoryEmitter.EmitReferenceLoad(expected, fixture.Target, 0);
        }

        void Payload(CliTypeIdentity type)
        {
            addresses.Emit(expected, WasmTargetLayout.Align(fixture.Target.ObjectHeaderSize,
                fixture.Scalars.GetValueLayout(type).Alignment));
            addresses.Emit(expected, AddressOperation.Add);
        }

        ImmutableArray<WasmInstruction> SlotAddress(int index)
        {
            var slot = new EmitterTestSupport.RecordingInstructionWriter();
            slot.Write(Local(WasmOpcodes.LocalGet, arguments));
            ManagedMemoryEmitter.EmitReferenceLoad(slot, fixture.Target, fixture.Layouts.ArrayDataPointerOffset);
            if (index != 0)
            {
                addresses.Emit(slot, index * fixture.Target.ObjectReferenceSize);
                addresses.Emit(slot, AddressOperation.Add);
            }
            return slot.ToInstructions();
        }
    }

    [Fact]
    public void KeepsAnObjectTheInvokeReturns()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var barrier = new RecordingWriteBarrier();
        var request = InvokeRequest(fixture, Type());

        Create(fixture, barrier).Emit(request, fixture.Writer);

        var call = fixture.Code.IndexOf(Local(WasmOpcodes.Call, InvokeHelper));
        Assert.Equal(Local(WasmOpcodes.LocalSet, request.Local(0, CliValueKind.ManagedReference)), fixture.Code[call + 1]);
        Assert.DoesNotContain(Local(WasmOpcodes.Call, fixture.Imports.Resolve(RuntimeImportSymbol.Allocate)), fixture.Code);
        Assert.Empty(barrier.Values);
    }

    // The invoke writes a struct into the box made before the call, which a collection may have made old by its end.
    [Fact]
    public void RecordsTheStructTheInvokeWroteIntoItsBox()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var structure = Type("Pair", valueType: true);
        var barrier = new RecordingWriteBarrier();
        var request = InvokeRequest(fixture, structure);
        var result = request.Local(0, CliValueKind.ManagedReference);

        Create(fixture, barrier).Emit(request, fixture.Writer);

        var code = fixture.Code;
        var call = code.IndexOf(Local(WasmOpcodes.Call, InvokeHelper));
        var allocated = code.IndexOf(Local(WasmOpcodes.Call, fixture.Imports.Resolve(RuntimeImportSymbol.Allocate)));
        Assert.True(allocated >= 0 && allocated < call);
        Assert.Equal(Local(WasmOpcodes.LocalGet, result), code[call - 4]);
        Assert.Equal(Local(WasmOpcodes.LocalGet, request.Local(1, CliValueKind.ManagedReference)), code[call - 1]);
        Assert.Equal([(result, structure)], barrier.Values);
    }

    [Fact]
    public void BoxesANullableResultFromTheFrameAfterTheCall()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var underlying = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var nullable = CliTypeIdentity.GenericInstantiation(Type("Nullable`1", valueType: true), [underlying]);
        fixture.NullableTypes.Add(nullable, underlying);
        var request = InvokeRequest(fixture, nullable);
        var context = request.Instruction.Context;
        context = context with
        {
            ValueLayout = context.ValueLayout with
            {
                MemberScratchOffsets = ImmutableDictionary<int, int>.Empty.Add(request.Instruction.Instruction.Offset, 32),
            },
        };
        request = request with { Call = request.Call with { Instruction = request.Instruction with { Context = context } } };

        Create(fixture).Emit(request, fixture.Writer);

        var call = fixture.Code.IndexOf(Local(WasmOpcodes.Call, InvokeHelper));
        Assert.Equal([32, 32], fixture.ValueAddresses.Select(address => address.Offset));
        Assert.Equal(call - 2, fixture.ValueAddresses[0].CodeIndex);
        var box = Assert.Single(fixture.NullableBoxes);
        Assert.Equal((underlying, context.ObjectTemporary, request.Local(0, CliValueKind.ManagedReference)),
            (box.Underlying, box.Source, box.Result));
        Assert.True(fixture.ValueAddresses[1].CodeIndex > call && box.CodeIndex == fixture.ValueAddresses[1].CodeIndex + 2);
    }

    private const int InvokeHelper = 90;

    private static RuntimeIntrinsicEmissionRequest InvokeRequest(ExpressionIntrinsicEmissionFixture fixture,
        CliTypeIdentity result, params CliTypeIdentity[] parameters)
    {
        var invoke = TypedMethod("Invoke", result, Type("Callback"), isStatic: false, parameters);
        var support = Support();
        support = support with { Methods = support.Methods.Add(invoke.CanonicalName, invoke) };
        var factory = Method("InvokeDelegate", CliValueKind.ManagedReference, isStatic: true,
            parameters: [CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference]);
        var request = fixture.Request(RuntimeIntrinsic.DelegateDynamicInvoke, factory,
            members: MemberExecutionPlan.Empty with { DelegateInvocation = support });
        var target = request.Instruction.Target;
        var indices = target.FunctionIndices with
        {
            DelegateInvokeHelpers = target.FunctionIndices.DelegateInvokeHelpers.Add(
                invoke.DeclaringType.CanonicalName, new WasmFunctionIndex(InvokeHelper)),
        };
        return request with
        {
            Call = request.Call with
            {
                Instruction = request.Instruction with { Target = target with { FunctionIndices = indices } },
            },
        };
    }

    private sealed class RecordingWriteBarrier : IReferenceWriteBarrierEmitter
    {
        public List<(int Local, CliTypeIdentity Stored)> Values { get; } = [];
        public List<ImmutableArray<WasmInstruction>> Addresses { get; } = [];

        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int addressLocal,
            CliTypeIdentity stored) => Values.Add((addressLocal, stored));

        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, CliTypeIdentity stored) =>
            throw new NotSupportedException();

        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code,
            Action<IWasmInstructionWriter> address, CliTypeIdentity stored)
        {
            var writer = new EmitterTestSupport.RecordingInstructionWriter();
            address(writer);
            Addresses.Add(writer.ToInstructions());
        }

        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int addressLocal, int bytesLocal) =>
            throw new NotSupportedException();
    }

    private static DelegateDynamicInvokePlan Support()
    {
        var unsupported = Method(
            "ThrowDynamicInvokeUnsupported",
            CliValueKind.ManagedReference,
            isStatic: true);
        var argument = Method(
            "ThrowDynamicInvokeArgument",
            CliValueKind.ManagedReference,
            isStatic: true);
        var count = Method(
            "ThrowDynamicInvokeParameterCount",
            CliValueKind.ManagedReference,
            isStatic: true);
        var invocation = Method(
            "ThrowTargetInvocation",
            CliValueKind.ManagedReference,
            isStatic: true,
            parameters: [CliValueKind.ManagedReference]);
        return new(
            ImmutableDictionary<string, MethodInstanceModel>.Empty,
            [],
            unsupported,
            argument,
            count,
            invocation);
    }

    private static MethodInstanceModel TypedMethod(
        string name,
        CliTypeIdentity result,
        CliTypeIdentity owner,
        bool isStatic,
        params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(result, parameters);
        var definition = new MethodDefinitionModel(
            EmitterTestSupport.EntryKey,
            EmitterTestSupport.TypeKey,
            name,
            isStatic,
            signature,
            1);
        return new(definition, owner, [], signature);
    }

    private static DelegateDynamicInvokeIntrinsicEmitter Create(
        ExpressionIntrinsicEmissionFixture fixture, IReferenceWriteBarrierEmitter? barrier = null, RecordingArguments? arguments = null) => new(
        fixture.Layouts,
        new AddressInstructionEmitter(fixture.Layouts),
        fixture.Layouts,
        fixture.Layouts,
        fixture.Scalars,
        fixture.Layouts,
        arguments ?? new RecordingArguments(),
        arguments ?? new RecordingArguments(),
        fixture.Imports,
        fixture.Exceptions,
        fixture.Roots,
        new KeyedDispatchEmitter(new ProgramNumberOrderer()),
        new ExceptionPayloadBlockEmitter(fixture.Layouts),
        fixture,
        fixture,
        fixture,
        barrier ?? new ReferenceWriteBarrierEmitter(fixture.Imports, new ReferenceWriteRecordPolicy(fixture.Scalars)),
        new ValueTemporaryStoreEmitter(new ValueTemporarySelector(fixture.Layouts)), new ValueTemporaryLoadEmitter(new ValueTemporarySelector(fixture.Layouts)), new NetWasm.Compiler.Wasm.Emission.StructResults.StackArgumentConventionFactory(), new NetWasm.Compiler.Wasm.Emission.StructResults.BufferResultConventionFactory());

    // Tells which arguments are checked, and writes a mark where a number is loaded from the object temporary.
    private sealed class RecordingArguments : IDynamicArgumentCheckEmitter, IDynamicArgumentLoadEmitter
    {
        public static WasmInstruction Loaded { get; } = WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(7777));

        public List<CliTypeIdentity> Checked { get; } = [];

        void IDynamicArgumentCheckEmitter.Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, CliTypeIdentity parameter) =>
            Checked.Add(parameter);

        void IDynamicArgumentLoadEmitter.Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, CliTypeIdentity parameter) =>
            code.Write(Loaded);
    }
}
