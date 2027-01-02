// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The constant trip loop unroller over in-memory bodies: `for (i = 0; i < 3; i++) sum = Step(sum, i)` runs its body once
// per value of i, and each copy reports the lines of the body it copies. ConstantTripLoopUnrollerCorpusTests holds what
// the copies compute and throw against desktop .NET.
public sealed class ConstantTripLoopUnrollerTests
{
    private static readonly AssemblyIdentity Assembly = new("ConstantTripLoopUnrollerUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly MethodInstanceModel Step = Method(0x06000001, "Step");
    private static readonly MethodDefinitionModel Owner =
        new(new(Assembly, 0x06000010), new(Assembly, 0x02000001), "Run", true, new MethodSignatureModel(Int32, [Int32]), 1);

    // Each copy's call reports the original call's offset, not that of the loop's entry branch the copies are spliced
    // in for, so a frame in a copy (a call that throws) reads as O0's.
    [Fact]
    public void EachCopyReportsTheBodysLines()
    {
        var body = Body();
        var call = body.Instructions.Single(static instruction => instruction.Operation == CilOperation.Call);

        var unrolled = new ConstantTripLoopUnroller(new IntCounterStepReader(), enabled: true).Rewrite(body);

        var calls = unrolled.Instructions.Where(static instruction => instruction.Operation == CilOperation.Call).ToArray();
        Assert.Equal(3, calls.Length);
        Assert.All(calls, copy => Assert.Equal(call.LineOffset, copy.LineOffset));
    }

    // Each copy's call is the body's call of the program as read.
    [Fact]
    public void EachCopyKeepsTheBodysCallSites()
    {
        var body = CallSiteStamps.Stamp(Body());
        var call = body.Instructions.IndexOf(body.Instructions.Single(static instruction => instruction.Operation == CilOperation.Call));

        var unrolled = new ConstantTripLoopUnroller(new IntCounterStepReader(), enabled: true).Rewrite(body);

        Assert.Equal(3, CallSiteStamps.Copies(body, unrolled, call));
        Assert.All(Enumerable.Range(0, body.Instructions.Length), index => CallSiteStamps.Copies(body, unrolled, index));
    }

    // A lowered runtime-async method's suspension return in the body is one in every copy (CilInstruction.Suspends):
    // without the mark, a suspension inside a try read as a return leaving the try (NW1002).
    [Fact]
    public void EachCopyKeepsASuspensionReturn()
    {
        var body = Body(returnsFromTheBody: true);
        var suspension = body.Instructions.First(static instruction => instruction.Operation == CilOperation.Return);
        body = body with
        {
            Instructions = body.Instructions.Replace(suspension, suspension with { Suspends = true }),
        };

        var unrolled = new ConstantTripLoopUnroller(new IntCounterStepReader(), enabled: true).Rewrite(body);

        Assert.NotSame(body, unrolled);
        var returns = unrolled.Instructions.Where(static instruction => instruction.Operation == CilOperation.Return).ToArray();
        Assert.Equal(4, returns.Length);
        Assert.Equal([true, true, true, false], returns.Select(static instruction => instruction.Suspends));
    }

    // A store through the counter's address could change how often the loop runs.
    [Fact]
    public void ACounterWhoseAddressIsTakenIsNotUnrolled()
    {
        var body = Body();
        body = body with
        {
            Instructions = body.Instructions.SetItem(0, body.Instructions[0] with { Operation = CilOperation.LoadLocalAddress }),
        };

        Assert.Same(body, new ConstantTripLoopUnroller(new IntCounterStepReader(), enabled: true).Rewrite(body));
    }

    // A protected region holds the whole loop or none of it: where its try, its handler or its filter starts inside, the
    // copies could not each have it.
    [Theory]
    [InlineData("around", true)]
    [InlineData("try", false)]
    [InlineData("handler", false)]
    [InlineData("filter", false)]
    public void OnlyARegionAroundTheLoopIsKept(string inside, bool unrolls)
    {
        var body = Body();
        var within = body.Instructions.First(static instruction => instruction.Operation == CilOperation.Call).Offset;
        var (first, last) = (body.Instructions[0].Offset, body.Instructions[^1].Offset);
        body = body with
        {
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Filter, inside == "try" ? within : first, 1, inside == "handler" ? within : last, 1, null,
                    inside == "filter" ? within : last),
            ],
        };

        Assert.Equal(unrolls, !ReferenceEquals(body, new ConstantTripLoopUnroller(new IntCounterStepReader(), enabled: true).Rewrite(body)));
    }

    // A branch goes forward within the body, or out of it: one that goes back, or into the loop from elsewhere, would run
    // other iterations than the copies do.
    [Theory]
    [InlineData("", true)]
    [InlineData("before the loop, past it", true)]
    [InlineData("before the loop, into its body", false)]
    [InlineData("back within the body", false)]
    [InlineData("after the loop, into its body", false)]
    public void ABranchOutOfTheLoopsShapeKeepsTheLoop(string branch, bool unrolls)
    {
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1);
        if (branch.StartsWith("before", StringComparison.Ordinal))
        {
            code.Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, branch.EndsWith("body", StringComparison.Ordinal) ? "inside" : "end");
        }
        code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "condition")
            .Label("head").Op(CilOperation.Nop)
            .Label("inside").Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Step)).Local(CilOperation.StoreLocal, 1);
        if (branch.StartsWith("back", StringComparison.Ordinal)) code.Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, "inside");
        code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 3).Branch(CilOperation.BranchIfLessThanSigned, "head");
        if (branch.StartsWith("after", StringComparison.Ordinal)) code.Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, "inside");
        var body = new CilMethodBody(Owner, 4, [CliValueKind.I4, CliValueKind.I4], code.Label("end").Local(CilOperation.LoadLocal, 1).Return().Build())
        {
            LocalSignatureTypes = [Int32, Int32],
        };

        Assert.Equal(unrolls, !ReferenceEquals(body, new ConstantTripLoopUnroller(new IntCounterStepReader(), enabled: true).Rewrite(body)));
    }

    // i in local 0, sum in local 1; the argument is the starting sum. With returnsFromTheBody, the body returns the sum
    // when the call answers zero.
    private static CilMethodBody Body(bool returnsFromTheBody = false)
    {
        var builder = new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1)
            .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "condition")
            .Label("head").Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Step)).Local(CilOperation.StoreLocal, 1);
        if (returnsFromTheBody)
        {
            builder = builder.Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, "next")
                .Local(CilOperation.LoadLocal, 1).Return().Label("next");
        }
        var code = builder
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 3)
            .Branch(CilOperation.BranchIfLessThanSigned, "head")
            .Local(CilOperation.LoadLocal, 1).Return().Build();
        return new(Owner, 4, [CliValueKind.I4, CliValueKind.I4], code) { LocalSignatureTypes = [Int32, Int32] };
    }

    private static MethodInstanceModel Method(int token, string name)
    {
        var signature = new MethodSignatureModel(Int32, [Int32, Int32]);
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, true, signature, 2);
        return new(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Steps", isValueType: false), [], signature);
    }
}
