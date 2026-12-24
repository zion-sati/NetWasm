// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static Constants.ConstantRewriteTestSupport;

// The proofs a body carries still describe it once its unreachable instructions are erased.
public sealed class UnreachableCodeEraserTests
{
    private static readonly CilMethodBody Original = Body(Instruction(0, CilOperation.Nop), Instruction(1, CilOperation.Return));
    private static readonly CilMethodBody Other = Body(Instruction(0, CilOperation.Return));
    private static readonly ControlFlowGraph Graph = new ControlFlowGraphBuilderFactory().Create().Build(Original);

    [Fact]
    public void RejectsAMissingBodyOrGraph()
    {
        Assert.Throws<ArgumentNullException>(() => new UnreachableCodeEraser(new Eraser(Original)).Erase(null!, Graph));
        Assert.Throws<ArgumentNullException>(() => new UnreachableCodeEraser(new Eraser(Original)).Erase(Original, null!));
    }

    [Fact]
    public void ABodyWithNothingToEraseStaysItself() =>
        Assert.Same(Original, new UnreachableCodeEraser(new Eraser(Original)).Erase(Original, Graph));

    [Fact]
    public void ABodyWithoutProofsGetsNone()
    {
        var erased = new UnreachableCodeEraser(new Eraser(Other)).Erase(Original, Graph);

        Assert.Equal(Other.Instructions, erased.Instructions);
        Assert.Null(erased.ArrayBoundsProof);
        Assert.Null(erased.IntegerCheckProof);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AProofThatDescribedTheBodyDescribesTheErasedOne(bool described)
    {
        var instructions = described ? Original.Instructions : Other.Instructions;
        var bounds = new ArrayBoundsProof(instructions, Original.Locals, Original.LocalSignatureTypes, [1]);
        var checks = new IntegerCheckProof(instructions, [1], []);
        var body = Original with { ArrayBoundsProof = bounds, IntegerCheckProof = checks };
        var result = Body(Instruction(0, CilOperation.Nop), Instruction(1, CilOperation.Return));

        var erased = new UnreachableCodeEraser(new Eraser(result)).Erase(body, Graph);

        Assert.Equal(result.Instructions, erased.Instructions);
        Assert.True(erased.ArrayBoundsProof!.Instructions == (described ? result.Instructions : instructions));
        Assert.True(erased.IntegerCheckProof!.Instructions == (described ? result.Instructions : instructions));
        Assert.Same(bounds.AccessOffsets, erased.ArrayBoundsProof.AccessOffsets);
        Assert.Same(checks.NonZeroDivisors, erased.IntegerCheckProof.NonZeroDivisors);
    }

    private sealed class Eraser(CilMethodBody result) : IUnreachableInstructionEraser
    {
        public CilMethodBody Erase(CilMethodBody body, ControlFlowGraph graph)
        {
            Assert.Same(Graph, graph);
            return result;
        }
    }
}
