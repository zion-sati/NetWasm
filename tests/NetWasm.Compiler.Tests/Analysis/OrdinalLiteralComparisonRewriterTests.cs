// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.OrdinalLiteralFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// The rewriter over fakes of the call form reader, the site finder and the helper resolver: which instructions it asks
// about, and what it writes where they say a literal is.
public sealed class OrdinalLiteralComparisonRewriterTests
{
    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        var fakes = new Fakes();
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralComparisonRewriter(null!, fakes, fakes, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralComparisonRewriter(fakes, null!, fakes, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralComparisonRewriter(fakes, fakes, null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralComparisonRewriter(fakes, fakes, fakes, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter(fakes).Rewrite(null!));
    }

    [Fact]
    public void ABodyWithoutAStringLiteralIsReturnedAsItIsWithoutAskingAnything()
    {
        var fakes = new Fakes();
        var body = Body(Argument(), Argument(), Call(Method("op_Equality", true, [StringType, StringType])));

        Assert.Same(body, Rewriter(fakes).Rewrite(body));
        Assert.Empty(fakes.ReadOffsets);
    }

    [Theory]
    [InlineData("bounds")]
    [InlineData("integer")]
    [InlineData("store")]
    public void ABodyWithAProofIsReturnedAsItIsBecauseProofsNameInstructionsByOffset(string proof)
    {
        var fakes = new Fakes();
        var plain = Body(Argument(), Literal("a"), Call(Method("op_Equality", true, [StringType, StringType])));
        var body = proof switch
        {
            "bounds" => plain with { ArrayBoundsProof = new(plain.Instructions, [], [], []) },
            "integer" => plain with { IntegerCheckProof = new(plain.Instructions, [], []) },
            _ => plain with { ArrayStoreProof = new(plain.Instructions, []) },
        };

        Assert.Same(body, Rewriter(fakes).Rewrite(body));
        Assert.Empty(fakes.ReadOffsets);
    }

    // The first call that can be is the third instruction: a literal and a string come before it.
    [Fact]
    public void EveryInstructionFromTheThirdIsReadAndOnlyAFormIsLookedForASite()
    {
        var fakes = new Fakes { Forms = { [3] = new OrdinalLiteralCallForm(0, 0, false, false) } };
        var body = Body(Argument(), Literal("a"), Argument(), Call(Method("op_Equality", true, [StringType, StringType])), Argument());

        var rewritten = Rewriter(fakes).Rewrite(body);

        Assert.Same(body, rewritten);
        Assert.Equal([2, 3, 4, 5], fakes.ReadOffsets);
        Assert.Equal([3], fakes.Sought);
    }

    [Fact]
    public void ALiteralOnTheRightBecomesItsArgumentsAndTheCallTheHelper()
    {
        var fakes = new Fakes { Forms = { [2] = Plain }, Sites = { [2] = new(1, 5, true) } };
        var body = Body(Argument(), Literal("abc"), Call(Method("op_Equality", true, [StringType, StringType])));

        var rewritten = Rewriter(fakes).Rewrite(body);

        // The literal "abc": the comparison, its length, the first and last chunks, then the call to the helper of its width.
        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.LoadInt32, CilOperation.LoadInt32,
                CilOperation.LoadInt32, CilOperation.Call, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(5), rewritten.Instructions[1].Operand);
        Assert.Equal(new CilOperand.ConstantI4(3), rewritten.Instructions[2].Operand);
        Assert.Same(fakes.Helper, ((CilOperand.MethodInstance)rewritten.Instructions[5].Operand).Value);
        Assert.Equal([4], fakes.HelperWidths);
        // The literal's one value became four.
        Assert.Equal(body.MaxStack + 3, rewritten.MaxStack);
    }

    [Fact]
    public void ALiteralOnTheLeftBecomesItsArgumentsAfterTheOtherOperand()
    {
        var fakes = new Fakes { Forms = { [2] = Plain }, Sites = { [2] = new(0, 5, false) } };
        var body = Body(Literal("abc"), Argument(), Call(Method("op_Equality", true, [StringType, StringType])));

        var rewritten = Rewriter(fakes).Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.LoadInt32, CilOperation.LoadInt32,
                CilOperation.LoadInt32, CilOperation.Call, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(5), rewritten.Instructions[1].Operand);
    }

    [Fact]
    public void ANegatedFormComparesTheHelpersResultWithZero()
    {
        var fakes = new Fakes { Forms = { [2] = new OrdinalLiteralCallForm(0, 0, false, true) }, Sites = { [2] = new(1, 0, true) } };
        var body = Body(Argument(), Literal("abc"), Call(Method("op_Inequality", true, [StringType, StringType])));

        var rewritten = Rewriter(fakes).Rewrite(body);

        Assert.Equal(
            [CilOperation.Call, CilOperation.LoadInt32, CilOperation.CompareEqual, CilOperation.Return],
            rewritten.Instructions.Skip(5).Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(0), rewritten.Instructions[6].Operand);
    }

    [Fact]
    public void AnOrdinalFormDropsTheComparisonConstantBeforeTheCall()
    {
        var fakes = new Fakes { Forms = { [3] = new OrdinalLiteralCallForm(0, 0, true, false) }, Sites = { [3] = new(1, 0, true) } };
        var body = Body(Argument(), Literal("abc"), Int32(4), Call(Method("Equals", true, [StringType, StringType, ComparisonType])));

        var rewritten = Rewriter(fakes).Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.LoadInt32, CilOperation.LoadInt32,
                CilOperation.LoadInt32, CilOperation.Call, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
    }

    [Fact]
    public void EveryComparisonOfABodyIsRewritten()
    {
        var fakes = new Fakes
        {
            Forms = { [2] = Plain, [5] = Plain },
            Sites = { [2] = new(1, 5, true), [5] = new(4, 6, true) },
        };
        var equality = Method("op_Equality", true, [StringType, StringType]);
        var body = Body(Argument(), Literal("a"), Call(equality), Argument(), Literal("b"), Call(equality));

        var rewritten = Rewriter(fakes).Rewrite(body);

        Assert.Equal(2, rewritten.Instructions.Count(instruction => instruction.Operation == CilOperation.Call));
        Assert.Equal(body.MaxStack + 3, rewritten.MaxStack);
        Assert.Equal([2, 2], fakes.HelperWidths);
    }

    // A branch into what the rewrite moves past would land in the middle of the new sequence.
    [Fact]
    public void AComparisonSomethingBranchesIntoIsLeftAlone()
    {
        var fakes = new Fakes { Forms = { [3] = Plain }, Sites = { [3] = new(2, 5, true) } };
        var body = Body(
            Op(CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Argument(),
            Literal("abc"),
            Call(Method("op_Equality", true, [StringType, StringType])));

        Assert.Same(body, Rewriter(fakes).Rewrite(body));
        Assert.Empty(fakes.HelperWidths);
    }

    private static readonly OrdinalLiteralCallForm Plain = new(5, 5, false, false);

    private static OrdinalLiteralComparisonRewriter Rewriter(Fakes fakes) => new(fakes, fakes, fakes, new NonFallthroughEntryFinder());

    private sealed class Fakes : IOrdinalLiteralCallFormReader, IOrdinalLiteralSiteFinder, IOrdinalLiteralHelperResolver
    {
        public Dictionary<int, OrdinalLiteralCallForm> Forms { get; } = [];

        public Dictionary<int, OrdinalLiteralSite> Sites { get; } = [];

        public List<int> ReadOffsets { get; } = [];

        public List<int> Sought { get; } = [];

        public List<int> HelperWidths { get; } = [];

        public MethodInstanceModel Helper { get; } = Method("OrdinalLiteral4", true, [StringType]);

        // The offsets are the instructions' indices, so the offset tells which instruction was read.
        public OrdinalLiteralCallForm? Read(CilInstruction instruction)
        {
            ReadOffsets.Add(instruction.Offset);
            return Forms.GetValueOrDefault(instruction.Offset);
        }

        public OrdinalLiteralSite? Find(ImmutableArray<CilInstruction> instructions, int call, OrdinalLiteralCallForm form)
        {
            Sought.Add(call);
            return Sites.TryGetValue(call, out var site) ? site : null;
        }

        public MethodInstanceModel Resolve(int chunkBytes)
        {
            HelperWidths.Add(chunkBytes);
            return Helper;
        }
    }
}
