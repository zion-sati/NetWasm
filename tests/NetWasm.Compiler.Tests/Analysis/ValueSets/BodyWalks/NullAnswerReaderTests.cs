// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class NullAnswerReaderTests
{
    private static readonly MethodInstanceModel IsMissing = Method(30, "IsMissing", Program, true, Bool, Int, AnyObject);

    [Theory]
    [InlineData(CilOperation.BranchIfFalse, 1)]
    [InlineData(CilOperation.BranchIfFalse, 0)]
    public void ATestThatGoesOnWhereTheArgumentIsNullTellsItsAnswer(CilOperation branch, int answer) =>
        Assert.Equal(new NullAnswer(1, answer), Read(At(CilOperation.LoadArgument, 1), To(branch, 4), Number(7), Op(CilOperation.Return),
            Number(answer), Op(CilOperation.Return)));

    [Fact]
    public void ATestThatFallsThroughWhereTheArgumentIsNullTellsItsAnswer() =>
        Assert.Equal(new NullAnswer(1, 1), Read(At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfTrue, 4), Number(1), Op(CilOperation.Return),
            Number(7), Op(CilOperation.Return)));

    // What inlining and branch merging leave: instructions that do nothing, and a return shared with the other side.
    [Fact]
    public void TheAnswerMayGoThroughBlocksThatDoNothingElse() =>
        Assert.Equal(new NullAnswer(1, 1), Read(Op(CilOperation.Nop), At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 5), Number(7),
            To(CilOperation.Branch, 7), Number(1), To(CilOperation.Branch, 7), Op(CilOperation.Nop), Op(CilOperation.Return)));

    public static TheoryData<string, CilInstruction[]> Silent => new()
    {
        { "no test", [Number(1), Op(CilOperation.Return)] },
        { "a test after other code", [Number(0), At(CilOperation.StoreLocal, 0), At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 6),
            Number(0), Op(CilOperation.Return), Number(1), Op(CilOperation.Return)] },
        { "a test of a local", [At(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return), Number(1), Op(CilOperation.Return)] },
        { "the argument returned", [At(CilOperation.LoadArgument, 0), Op(CilOperation.Return)] },
        { "an answer that is no truth value", [At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return),
            Number(2), Op(CilOperation.Return)] },
        { "a computed answer", [At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return),
            At(CilOperation.LoadArgument, 0), Op(CilOperation.Return)] },
        { "two constants", [At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return),
            Number(1), Number(0), Op(CilOperation.Add), Op(CilOperation.Return)] },
        { "a throw", [At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return),
            Op(CilOperation.LoadNull), Op(CilOperation.Throw)] },
        { "another test", [At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return),
            At(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfFalse, 2), Number(1), Op(CilOperation.Return)] },
        { "an endless loop", [At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return),
            To(CilOperation.Branch, 4)] },
    };

    [Theory]
    [MemberData(nameof(Silent))]
    public void OtherCodeTellsNothing(string shape, CilInstruction[] code)
    {
        Assert.NotEmpty(shape);
        Assert.Null(Read(code));
    }

    // Only a static method's own code that is what a call runs, and that gives a truth value, is read.
    [Fact]
    public void OnlyAStaticMethodWhoseBodyRunsIsRead()
    {
        CilInstruction[] code = [At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4), Number(0), Op(CilOperation.Return), Number(1), Op(CilOperation.Return)];
        Assert.NotNull(Read(code));

        Assert.Null(Reader([]).Read(IsMissing));
        Assert.Null(Read(IsMissing with { Definition = IsMissing.Definition with { IsIntrinsic = true } }, code));
        Assert.Null(Read(Method(31, "IsMissing", Node, false, Bool, AnyObject), code));
        Assert.Null(Read(Method(32, "Find", Program, true, AnyObject, Int, AnyObject), At(CilOperation.LoadArgument, 1), To(CilOperation.BranchIfFalse, 4),
            At(CilOperation.LoadArgument, 1), Op(CilOperation.Return), Op(CilOperation.LoadNull), Op(CilOperation.Return)));
    }

    [Fact]
    public void TheCalleeIsRequired() => Assert.Throws<ArgumentNullException>("callee", () => Reader([]).Read(null!));

    private static NullAnswer? Read(params CilInstruction[] code) => Read(IsMissing, code);

    private static NullAnswer? Read(MethodInstanceModel method, params CilInstruction[] code) => Reader([Body(method, [Int], code)]).Read(method);

    private static NullAnswerReader Reader(ManagedMethodBody[] bodies) =>
        new(Lookups.Of(bodies.ToImmutableDictionary(static body => body.Method.CanonicalName)), RunningBodies());
}
