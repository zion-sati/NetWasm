// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

// In-memory instructions, flows and facts for the actors that plan managed addresses' null checks.
internal static class ByRefFixture
{
    public const CliValueKind Address = CliValueKind.ManagedAddress;
    public const CliValueKind Native = CliValueKind.NativeInt;
    public const CliValueKind Int = CliValueKind.I4;
    public const CliValueKind Long = CliValueKind.I8;

    public static readonly AssemblyIdentity Assembly = new("fixture");
    public static readonly CliTypeIdentity UInt64Type = CliTypeIdentity.Primitive("u8", Long);
    public static readonly CliTypeIdentity Int32Type = CliTypeIdentity.Primitive("i4", Int);
    // A struct, whose size the target decides.
    public static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true);
    public static readonly CilOperand None = new CilOperand.None();

    public static CilInstruction Op(CilOperation operation, CilOperand? operand = null, int offset = 0) =>
        new(offset, offset + 1, operation, operand ?? None);

    public static CilInstruction Op(CilOperation operation, int index) => Op(operation, new CilOperand.Index(index));

    public static CilInstruction Typed(CilOperation operation, CliTypeIdentity type) => Op(operation, new CilOperand.TypeIdentity(type));

    public static CilInstruction Constant(int value) => Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    // A call of the method implementing the intrinsic, which IntrinsicCalls reads by its name.
    public static CilInstruction Call(RuntimeIntrinsic intrinsic, CliTypeIdentity? argument, params CliValueKind[] parameters) =>
        Call(intrinsic.ToString(), argument, parameters);

    public static CilInstruction Call(string name, CliTypeIdentity? argument, params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(Address, parameters);
        return Op(CilOperation.Call, new CilOperand.MethodInstance(new(
            new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, true, signature, 1),
            Pair, argument is null ? [] : [argument], signature)));
    }

    // The address of a static whose initial data is that long; none for 0.
    public static CilInstruction Table(int length) => Op(CilOperation.LoadStaticFieldAddress, new CilOperand.FieldInstance(new(
        new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "Table", CliValueKind.ValueType, IsStatic: true)
        {
            InitialData = [.. new byte[length]],
        }, Pair, Pair)));

    // The instructions at offsets 0, 1, 2 ... and the stack each starts with; one given no stack has none.
    public static ValidatedControlFlowGraph Flow(CilInstruction[] code, params CliValueKind[]?[] stacks)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, Address, Address, Address), 1);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(new CilMethodBody(method, 8, [Address, Int, Int],
            [.. code.Select((instruction, offset) => instruction with { Offset = offset, NextOffset = offset + 1 })]));
        return new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            stacks.Select((stack, offset) => (Stack: stack, Offset: offset)).Where(entry => entry.Stack is not null)
                .ToImmutableDictionary(entry => entry.Offset, entry => entry.Stack!.ToImmutableArray()));
    }

    public static ByRefMethodFacts Facts(
        Slot[]? exposed = null,
        Dictionary<Slot, int>? stores = null,
        Dictionary<int, Int128>? offsets = null,
        Dictionary<int, ImmutableHashSet<ArrayIndexBound>>? bounds = null,
        ImmutableHashSet<int>? nonNullArguments = null) =>
        new((exposed ?? []).ToHashSet(), stores ?? [], offsets ?? [], bounds ?? [], nonNullArguments ?? []);

    public static ByRefBlockState State(params AddressOrigin[] stack) => new(stack, AddressWitnesses.Empty, StoredValues.Empty);

    public static AddressOrigin Loaded(Slot slot) => new(AddressOriginKind.Loaded, slot);

    public static AddressOrigin Valued(LinearValue? value) => AddressOrigin.Unknown with { Value = value };

    public static LinearValue Linear(Slot slot, Int128 constant) => LinearValue.Of(slot) with { Constant = constant };

    public static Slot Argument(int index) => (true, index);

    public static Slot Local(int index) => (false, index);

    internal sealed class IntrinsicCalls : IIntrinsicCallReader
    {
        public IntrinsicCall? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var callee } } &&
            Enum.TryParse<RuntimeIntrinsic>(callee.Definition.Name, out var intrinsic)
                ? new(callee, intrinsic)
                : null;
    }
}
