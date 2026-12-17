// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

public sealed class DispatchReceiverBoundResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("Bounds");
    private static readonly CliTypeIdentity Owner = Type("Owner");
    private static readonly CliTypeIdentity Contract = Type("IContract");
    private static readonly CliTypeIdentity Specific = Type("ISpecific");
    private static readonly CliTypeIdentity Value = CliTypeIdentity.Named(Assembly, "Bounds", "Value", isValueType: true);

    public enum Producer
    {
        Local,
        InstanceReceiver,
        Parameter,
        Field,
        Cast,
        Construction,
        Constrained,
    }

    // Whatever pushes a virtual call's receiver, its declared type only claims what the reference is: code that
    // re-types memory can put another type's object behind it, so no producer bounds the call.
    [Theory]
    [InlineData(Producer.Local)]
    [InlineData(Producer.InstanceReceiver)]
    [InlineData(Producer.Parameter)]
    [InlineData(Producer.Field)]
    [InlineData(Producer.Cast)]
    [InlineData(Producer.Construction)]
    [InlineData(Producer.Constrained)]
    public void AVirtualCallHasNoStaticReceiverBound(Producer producer)
    {
        var previous = producer switch
        {
            Producer.Local => Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Producer.InstanceReceiver => Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Producer.Parameter => Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Producer.Field => Instruction(0, CilOperation.LoadField, new CilOperand.FieldInstance(new(
                new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "field",
                    CliValueKind.ManagedReference, false), Owner, Specific))),
            Producer.Cast => Instruction(0, CilOperation.CastClass, new CilOperand.TypeIdentity(Specific)),
            Producer.Construction => Instruction(0, CilOperation.NewObject, new CilOperand.MethodInstance(
                Method(".ctor", Specific, isStatic: false))),
            _ => Instruction(0, CilOperation.Constrained, new CilOperand.TypeIdentity(Specific)),
        };

        Assert.Null(Resolve([previous, Call(1)], [Specific]));
    }

    // A struct's base.Equals(other) and base.GetHashCode() box the struct and call ValueType's
    // method non-virtually; the dispatch on the receiver's type reaches only that struct
    // (issue 223's class), not every boxed value type in the program.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ANonVirtualCallReachesOnlyTheTypeItsReceiverWasBoxedFrom(int arguments)
    {
        ImmutableArray<CilInstruction> loads =
            [Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(1)), Instruction(2, CilOperation.LoadNull, new CilOperand.None())];

        Assert.Equal(Value, Resolve(
            [Instruction(0, CilOperation.Box, new CilOperand.TypeIdentity(Value)), .. loads[..arguments], Instruction(arguments + 1, CilOperation.Call, new CilOperand.None())],
            [], arguments: arguments));
    }

    public static TheoryData<string> UnprovenBoxes =>
        ["no box", "first", "computed argument", "entered", "handler", "filter", "nullable", "reference", "open"];

    [Theory]
    [MemberData(nameof(UnprovenBoxes))]
    public void ANonVirtualCallIsUnboundWhereTheBoxIsUnproven(string shape)
    {
        var box = Instruction(0, CilOperation.Box, new CilOperand.TypeIdentity(Value));
        var call = Instruction(2, CilOperation.Call, new CilOperand.None());
        var load = Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(1));
        ImmutableArray<CilInstruction> instructions = shape switch
        {
            "no box" => [Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)), load, call],
            "first" => [load with { Offset = 0, NextOffset = 1 }, call with { Offset = 1, NextOffset = 2 }],
            "computed argument" => [box, Instruction(1, CilOperation.Duplicate, new CilOperand.None()), call],
            "entered" => [box, load, call, Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(1))],
            "handler" or "filter" => [box, load, call],
            "nullable" => [box with { Operand = new CilOperand.TypeIdentity(CliTypeIdentity.GenericInstantiation(
                CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "Nullable`1", isValueType: true), [Value])) }, load, call],
            "reference" => [box with { Operand = new CilOperand.TypeIdentity(Specific) }, load, call],
            _ => [box with { Operand = new CilOperand.TypeIdentity(CliTypeIdentity.GenericParameter(true, 0)) }, load, call],
        };

        // A handler or filter that starts at the load enters it with another stack.
        Assert.Null(Resolve(instructions, [], arguments: shape == "first" ? 2 : 1, callIndex: shape == "entered" ? 2 : null,
            handlerAt: shape == "handler" ? 1 : null, filterAt: shape == "filter" ? 1 : null));
    }

    private static CliTypeIdentity? Resolve(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CliTypeIdentity> locals,
        int? handlerAt = null,
        int? filterAt = null,
        int arguments = 0,
        int? callIndex = null)
    {
        var caller = Method("Run", Owner, isStatic: false, parameters: [Specific]);
        var body = new CilMethodBody(caller.Definition, 2, [.. locals.Select(static type => type.StackKind)], instructions)
        {
            LocalSignatureTypes = locals,
            ExceptionRegions = handlerAt is null && filterAt is null
                ? []
                : [new(filterAt is null ? CilExceptionRegionKind.Catch : CilExceptionRegionKind.Filter,
                    0, 1, handlerAt ?? 0, 1, null, filterAt)],
        };
        var declaration = Method("Invoke", Contract, isStatic: false,
            parameters: [.. Enumerable.Repeat(Specific, arguments)]);
        return new DispatchReceiverBoundResolver(new FixedTypeOperands(), new NullableTypeResolver()).Resolve(
            new ReachabilityInstructionRequest(caller, body), callIndex ?? instructions.Length - 1, declaration);
    }

    private static CilInstruction Call(int offset) =>
        Instruction(offset, CilOperation.CallVirtual, new CilOperand.None());

    private static CilInstruction Instruction(int offset, CilOperation operation, CilOperand operand) =>
        new(offset, offset + 1, operation, operand);

    private static MethodInstanceModel Method(
        string name,
        CliTypeIdentity declaringType,
        bool isStatic,
        ImmutableArray<CliTypeIdentity> parameters = default)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.Primitive("void", CliValueKind.Void),
            [.. parameters.IsDefault ? [] : parameters]);
        return new(new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, isStatic,
            signature, 1), declaringType, [], signature);
    }

    private static CliTypeIdentity Type(string name) =>
        CliTypeIdentity.Named(Assembly, "Bounds", name, isValueType: false);

    private sealed class FixedTypeOperands : ITypeOperandResolver
    {
        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) =>
            ((CilOperand.TypeIdentity)instruction.Operand).Value;
    }
}
