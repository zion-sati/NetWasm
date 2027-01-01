// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ReceiverDereferences;

// An instance method whose first call is one of another method, with one argument, on what its body pushes for it.
public sealed class ReceiverCheckKeeperTests
{
    private static readonly EntityKey Known = new(Assembly, 0x06000042);

    [Theory]
    [InlineData("passes its instance on", 1)]
    [InlineData("passes its instance on past nops", 3)]
    [InlineData("pushes more below", 3)]
    public void TheFirstCallChecksTheInstance(string shape, int past)
    {
        var body = Body(Code(shape, Called()));

        var kept = Keeper().Keep(body);

        var call = Array.FindIndex([.. body.Instructions], static instruction => instruction.Operation == CilOperation.Call);
        Assert.Equal(past + 1, call);
        Assert.Equal(body.Instructions.SetItem(call, body.Instructions[call] with { Operation = CilOperation.CallVirtual }), kept!.Instructions);
    }

    [Theory]
    [InlineData("passes another argument")]
    [InlineData("passes a constant")]
    [InlineData("passes its instance second")]
    [InlineData("passes a field of its instance")]
    [InlineData("calls with too little pushed")]
    [InlineData("branches first")]
    [InlineData("makes a callvirt first")]
    public void AnyOtherStartKeepsNoCheck(string shape) => Assert.Null(Keeper().Keep(Body(Code(shape, Called()))));

    // A callvirt of a virtual method could reach an override; a static method, a value type's or one without a body here has no
    // receiver that a callvirt checks as this one does.
    [Theory]
    [InlineData("static")]
    [InlineData("virtual")]
    [InlineData("without a body")]
    [InlineData("of a value type")]
    [InlineData("that the compiler replaces")]
    [InlineData("that is unknown")]
    public void ACallOfAMethodThatCannotCheckKeepsNoCheck(string called) =>
        Assert.Null(Keeper().Keep(Body(Code("passes its instance on", called == "that is unknown" ? null : Called(called)))));

    // The method's own handler would see what the call throws.
    [Theory]
    [InlineData(0, 3, false)]
    [InlineData(3, 1, true)]
    public void ACallInATryKeepsNoCheck(int start, int length, bool keeps)
    {
        var body = Body(Code("passes its instance on", Called())) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, start, length, 4, 1, null, null)],
        };

        Assert.Equal(keeps, Keeper().Keep(body) is not null);
    }

    [Fact]
    public void RejectsMissingParts()
    {
        Assert.Throws<ArgumentNullException>(() => new ReceiverCheckKeeper(null!, new Intrinsics()));
        Assert.Throws<ArgumentNullException>(() => new ReceiverCheckKeeper(new OperandMethodResolver(), null!));
        Assert.Throws<ArgumentNullException>(() => Keeper().Keep(null!));
    }

    private static ReceiverCheckKeeper Keeper() => new(new OperandMethodResolver(), new Intrinsics());

    private static (CilOperation, CilOperand?)[] Code(string shape, MethodInstanceModel? called)
    {
        (CilOperation, CilOperand?) call = (CilOperation.Call, called is null ? null : new CilOperand.MethodInstance(called));
        (CilOperation, CilOperand?) number = (CilOperation.LoadInt32, new CilOperand.ConstantI4(7));
        (CilOperation, CilOperand?)[] pushed = shape switch
        {
            "passes its instance on" => [Argument(0), Argument(1)],
            "passes its instance on past nops" => [(CilOperation.Nop, null), Argument(0), (CilOperation.Nop, null), number],
            "pushes more below" => [number, Argument(1), Argument(0), (CilOperation.LoadNull, null)],
            "passes another argument" => [Argument(1), Argument(0)],
            "passes a constant" => [(CilOperation.LoadNull, null), Argument(0)],
            "passes its instance second" => [Argument(0), Argument(1), Argument(0)],
            "passes a field of its instance" => [Argument(0), (CilOperation.LoadField, new CilOperand.Entity(new(Assembly, 0x04000001))), Argument(1)],
            "calls with too little pushed" => [Argument(0)],
            "branches first" => [(CilOperation.Branch, Target(1)), Argument(0), Argument(1)],
            _ => [Argument(0), Argument(1), (CilOperation.CallVirtual, call.Item2)],
        };
        return [.. pushed, call, (CilOperation.Return, null)];
    }

    private static MethodInstanceModel Called(string kind = "plain")
    {
        var number = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var definition = new MethodDefinitionModel(kind == "that the compiler replaces" ? Known : new(Assembly, 0x06000041),
            new(Assembly, 0x02000001), "Find", kind == "static",
            MethodSignatureModel.Create(number, kind == "static" ? [number, number] : [number]), kind == "without a body" ? 0 : 1)
        {
            IsVirtual = kind == "virtual",
        };
        return new(definition, CliTypeIdentity.Named(Assembly, "", "Owner", kind == "of a value type"), [], definition.Signature);
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return method == Known;
        }
    }

    private static (CilOperation, CilOperand?) Argument(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilMethodBody Body((CilOperation Operation, CilOperand? Operand)[] code) =>
        InliningShapes.Body([], [.. code.Select(static (item, offset) => I(offset, item.Operation, item.Operand))]);
}
