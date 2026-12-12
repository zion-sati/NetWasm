// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownConstantArgumentRewriterTests
{
    private static readonly MethodInstanceModel Decides = Method("Decides", 60, 2, returns: false, parameterType: Mode);

    // The fixed argument's loads become its constant: on entry, and after a store of a constant Mode admits. A store of
    // one it does not admit (which may load as another value), a load reading two values, and the argument the copy does
    // not fix stay loads.
    [Fact]
    public void EachLoadReadingOneAdmittedConstantBecomesIt()
    {
        var body = Body(Copy(Decides, new KnownArgument(0, new KnownInt32(2))),
            Argument(0, 0), Constant(1, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
            Argument(1, 0), Row(CilOperation.Pop, 1),
            Constant(3, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.Pop, 1),
            Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(14)),
            Constant(1, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.Pop, 1),
            Constant(9, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(new CilOperand.ConstantI4(2), LoadedConstant(rewritten, 0));
        Assert.Equal(new CilOperand.ConstantI4(3), LoadedConstant(rewritten, 8));
        Assert.All((int[])[4, 10, 14, 18], index => Assert.Same(body.Instructions[index], rewritten.Instructions[index]));
        Assert.Equal(body.Instructions.Length, rewritten.Instructions.Length);
    }

    // A method no copy, a copy that fixes only objects, and a copy whose constant no load reads stay as they are, as does
    // a constant fixed to an instance method's this, which holds none. A body with no constant fixed is not read.
    [Fact]
    public void ABodyWithNoConstantToApplyIsLeftAsItIs()
    {
        var plain = Body(Decides, Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        var objects = Body(Copy(Decides, new KnownArgument(0, KnownNull.Instance)), Argument(0, 0), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));
        var unread = Body(Copy(Decides, new KnownArgument(0, new KnownInt32(2))), Argument(1, 0), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));
        var instance = Method("Instance", 61, 1, isStatic: false, returns: false, parameterType: Mode);
        var self = Body(Copy(instance, new KnownArgument(0, new KnownInt32(1))), Argument(0, 0), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        var counting = new CountingAnalyzer(Analyzer());
        var reading = new KnownConstantArgumentRewriter(counting, Values(), new Constants());
        Assert.Same(plain, reading.Rewrite(plain));
        Assert.Same(objects, reading.Rewrite(objects));
        Assert.Equal(0, counting.Count);
        Assert.Same(unread, Rewriter().Rewrite(unread));
        Assert.Same(self, Rewriter().Rewrite(self));
        var none = plain with { MethodInstance = null };
        Assert.Same(none, Rewriter().Rewrite(none));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new KnownConstantArgumentRewriter(null!, Values(), new Constants()));
        Assert.Throws<ArgumentNullException>(() => new KnownConstantArgumentRewriter(Analyzer(), null!, new Constants()));
        Assert.Throws<ArgumentNullException>(() => new KnownConstantArgumentRewriter(Analyzer(), Values(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static KnownConstantArgumentRewriter Rewriter() => new(Analyzer(), Values(), new Constants());

    private static CilOperand LoadedConstant(CilMethodBody body, int index)
    {
        Assert.Equal(CilOperation.LoadInt32, body.Instructions[index].Operation);
        return body.Instructions[index].Operand;
    }
}
