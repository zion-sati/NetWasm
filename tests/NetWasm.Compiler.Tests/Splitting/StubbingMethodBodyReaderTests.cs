// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests.Splitting;

public sealed class StubbingMethodBodyReaderTests
{
    private static readonly MethodInstanceModel Unknown =
        SplittingFixtures.Instance(SplittingFixtures.Method(9, "Unknown", CliValueKind.ManagedReference));

    private readonly StubbingMethodBodyReader _reader =
        new(new Bodies(), new CodeSplittingStubs(new HashSet<EntityKey> { SplittingFixtures.Key(2) }, Unknown));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsABodyNoPieceOwnsAsItIs(bool instance)
    {
        var body = Read(SplittingFixtures.Method(1, "Main"), instance);

        Assert.Equal([CilOperation.Branch], body.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(7, body.MaxStack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APiecesVoidLambdaDropsTheUnknownValue(bool instance)
    {
        var body = Read(SplittingFixtures.Method(2, "Lambda"), instance);

        AssertStub(body, CilOperation.Pop);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APiecesLambdaReturnsTheUnknownValueAsItsReturnType(bool instance)
    {
        var method = SplittingFixtures.Method(2, "Lambda", CliValueKind.I4);

        var body = Read(method, instance);

        AssertStub(body, CilOperation.UnboxAny);
        Assert.Equal(new CilOperand.TypeIdentity(method.Signature.ReturnSignatureType), body.Instructions[1].Operand);
    }

    [Fact]
    public void NeedsAReaderAndStubs()
    {
        var stubs = new CodeSplittingStubs(new HashSet<EntityKey>(), Unknown);

        Assert.Throws<ArgumentNullException>(() => new StubbingMethodBodyReader(null!, stubs));
        Assert.Throws<ArgumentNullException>(() => new StubbingMethodBodyReader(new Bodies(), null!));
    }

    private CilMethodBody Read(MethodDefinitionModel method, bool instance) => instance
        ? _reader.ReadMethodBody(SplittingFixtures.Instance(method))
        : _reader.ReadMethodBody(method);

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

    private sealed class Bodies : IMethodBodyReader
    {
        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => new(method, 7, [CliValueKind.I4],
            [new CilInstruction(0, 2, CilOperation.Branch, new CilOperand.None())])
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
            MissingMember = new(MissingMemberKind.Method, "Gone()", method.Name, 0, "missing"),
        };

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) =>
            ReadMethodBody(method.Definition) with { MethodInstance = method };
    }
}
