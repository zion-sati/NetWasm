// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class DroppedTypeReadRewriterTests
{
    private static readonly NonNullBodyFlow BodyFlow = new(
        new ControlFlowGraphBuilderFactory().Create(),
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository()),
        Flow());

    private static readonly (CilOperation, CilOperand?) ReadType = (CilOperation.GetObjectType, null);
    private static readonly (CilOperation, CilOperand?) Pop = (CilOperation.Pop, null);

    private static CilMethodBody Rewrite(CilMethodBody body) => new DroppedTypeReadRewriter(BodyFlow, new NonFallthroughEntryFinder()).Rewrite(body);

    private static CilMethodBody Code(params (CilOperation, CilOperand?)[] code) => Body(Method(1, returns: Void, parameters: [Object]), code).Body;

    // A null argument throws at the first read, and the type itself is no null.
    [Fact]
    public void TheTypeOfAnObjectThatIsNotNullIsNotRead()
    {
        var body = Rewrite(Code(New(Owner), ReadType, (CilOperation.Nop, null), Pop, Arg(0), ReadType, Pop, Arg(0), ReadType, ReadType, Pop, Ret()));

        Assert.Equal("NewObject Nop Nop Pop LoadArgument GetObjectType Pop LoadArgument GetObjectType Nop Pop Return",
            string.Join(" ", body.Instructions.Select(static instruction => instruction.Operation)));
        Assert.Equal(new CilOperand.None(), body.Instructions[1].Operand);
    }

    // One that is used, one whose drop another path reaches, past a nop or at once, and one that may be of a null.
    [Fact]
    public void AnyOtherReadStays()
    {
        foreach (var body in new[]
        {
            Body(Method(1, returns: Void, parameters: [Object]), [New(Owner), ReadType, StoreLocal(0), Ret()], [Object]).Body,
            Code(LoadInt32One, Branch(CilOperation.BranchIfTrue, 5), New(Owner), ReadType, Branch(CilOperation.Branch, 6), Arg(0), Pop, Ret()),
            Code(LoadInt32One, Branch(CilOperation.BranchIfTrue, 4), Arg(0), Branch(CilOperation.Branch, 6), New(Owner), ReadType, Pop, Ret()),
            Code(LoadInt32One, Branch(CilOperation.BranchIfTrue, 4), Arg(0), Branch(CilOperation.Branch, 7), New(Owner), ReadType, (CilOperation.Nop, null), Pop,
                Ret()),
            Code(LoadInt32One, Branch(CilOperation.BranchIfTrue, 4), Arg(0), Branch(CilOperation.Branch, 6), New(Owner), ReadType, (CilOperation.Nop, null), Pop,
                Ret()),
            Code(Arg(0), ReadType, Pop, Ret()),
            Code(Arg(0), Pop, Ret()),
            Code(New(Owner), ReadType, Pop, Ret()) with { MethodInstance = null },
        })
        {
            Assert.Same(body, Rewrite(body));
        }
    }

    private static (CilOperation, CilOperand?) LoadInt32One => (CilOperation.LoadInt32, new CilOperand.ConstantI4(1));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new DroppedTypeReadRewriter(null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new DroppedTypeReadRewriter(BodyFlow, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
