// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class PushedValueCounterTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Fixture", "Holder", isValueType: false);

    [Theory]
    [InlineData(CilOperation.Call, CliValueKind.Void, 0)]
    [InlineData(CilOperation.Call, CliValueKind.I4, 1)]
    [InlineData(CilOperation.CallVirtual, CliValueKind.Void, 0)]
    [InlineData(CilOperation.CallVirtual, CliValueKind.I8, 1)]
    public void ACallLeavesWhatItsMethodReturns(CilOperation operation, CliValueKind returned, int pushed) =>
        Assert.Equal(pushed, new PushedValueCounter(new Calls(Method(returned))).Count(At(operation)));

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.NewObject)]
    public void ACallOfAnUnknownMethodAndANewObjectLeaveOneValue(CilOperation operation) =>
        Assert.Equal(1, new PushedValueCounter(new Calls(null)).Count(At(operation)));

    [Theory]
    [InlineData(CliValueKind.Void, 0)]
    [InlineData(CliValueKind.F8, 1)]
    public void ACallThroughAPointerLeavesWhatItsSignatureReturns(CliValueKind returned, int pushed) =>
        Assert.Equal(pushed, new PushedValueCounter(new Calls(null)).Count(At(CilOperation.CallIndirect) with
        {
            Operand = new CilOperand.CallSite(MethodSignatureModel.Create(returned)),
        }));

    [Theory]
    [InlineData(CilOperation.LoadLocal, 1)]
    [InlineData(CilOperation.Duplicate, 2)]
    [InlineData(CilOperation.StoreField, 0)]
    [InlineData(CilOperation.Branch, 0)]
    [InlineData(CilOperation.BranchIfEqual, 0)]
    [InlineData(CilOperation.Throw, 0)]
    [InlineData(CilOperation.Rethrow, 0)]
    [InlineData(CilOperation.EndFilter, 0)]
    [InlineData(CilOperation.Leave, 0)]
    [InlineData(CilOperation.EndFinally, 0)]
    [InlineData(CilOperation.Return, 0)]
    [InlineData(CilOperation.NewRectangularArray, 1)]
    [InlineData(CilOperation.LoadRectangularArrayElement, 1)]
    [InlineData(CilOperation.StoreRectangularArrayElement, 0)]
    public void AnyOtherInstructionLeavesWhatItsOperationSays(CilOperation operation, int pushed) =>
        Assert.Equal(pushed, new PushedValueCounter(new Calls(null)).Count(At(operation)));

    [Fact]
    public void NeedsTheMethodsCallsReach() =>
        Assert.Throws<ArgumentNullException>(() => new PushedValueCounter(null!));

    private static CilInstruction At(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static MethodInstanceModel Method(CliValueKind returned)
    {
        var signature = MethodSignatureModel.Create(returned);
        return new(new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "M", true, signature, 1), Holder, [], signature);
    }

    private sealed class Calls(MethodInstanceModel? method) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => method;
    }
}
