// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests.Splitting;

public sealed class LazyPieceBodyStubberTests
{
    private static readonly MethodInstanceModel Unknown =
        SplittingFixtures.Instance(SplittingFixtures.Method(9, "Unknown", CliValueKind.ManagedReference));

    [Fact]
    public void AVoidLambdaDropsTheUnknownValue() => AssertStub(Stub(CliValueKind.Void), CilOperation.Pop);

    [Fact]
    public void ALambdaReturnsTheUnknownValueAsItsReturnType()
    {
        var body = Stub(CliValueKind.I4);

        AssertStub(body, CilOperation.UnboxAny);
        Assert.Equal(new CilOperand.TypeIdentity(Lambda(CliValueKind.I4).Signature.ReturnSignatureType), body.Instructions[1].Operand);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var stubber = new LazyPieceBodyStubber();
        var lambda = Lambda(CliValueKind.Void);

        Assert.Throws<ArgumentNullException>("body", () => stubber.Stub(null!, lambda, Unknown));
        Assert.Throws<ArgumentNullException>("lambda", () => stubber.Stub(Body(lambda), null!, Unknown));
        Assert.Throws<ArgumentNullException>("unknown", () => stubber.Stub(Body(lambda), lambda, null!));
    }

    private static CilMethodBody Stub(CliValueKind returns) =>
        new LazyPieceBodyStubber().Stub(Body(Lambda(returns)), Lambda(returns), Unknown);

    private static MethodInstanceModel Lambda(CliValueKind returns) =>
        SplittingFixtures.Instance(SplittingFixtures.Method(2, "Lambda", returns));

    // Calls Unknown, does what the lambda's return type asks with its value, and returns, with nothing of the old body.
    private static void AssertStub(CilMethodBody body, CilOperation convert)
    {
        Assert.Equal([CilOperation.Call, convert, CilOperation.Return],
            body.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.MethodInstance(Unknown), body.Instructions[0].Operand);
        foreach (var (before, after) in body.Instructions.Zip(body.Instructions.Skip(1)))
            Assert.Equal(before.NextOffset, after.Offset);
        Assert.Equal(1, body.MaxStack);
        Assert.Empty(body.Locals);
        Assert.Empty(body.ExceptionRegions);
        Assert.Null(body.MissingMember);
    }

    private static CilMethodBody Body(MethodInstanceModel method) => new(method.Definition, 7, [CliValueKind.I4],
        [new CilInstruction(0, 2, CilOperation.Branch, new CilOperand.None())])
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
        MissingMember = new(MissingMemberKind.Method, "Gone()", method.Definition.Name, 0, "missing"),
    };
}
