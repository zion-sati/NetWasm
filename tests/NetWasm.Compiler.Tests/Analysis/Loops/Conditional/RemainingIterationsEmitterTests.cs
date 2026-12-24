// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// Copies of whole array loops run on desktop in ConditionalLoopVectorizerTests, where a mark tests its index.
public sealed class RemainingIterationsEmitterTests
{
    [Fact]
    public void TheCopyMarksEachElementAndKeepsItsBranches()
    {
        var code = Emit(readTo: 29);

        Assert.Equal(
            ["LoadInt32", "Branch", "LoadArgument", "Nop", "LoadLocal", "Nop", "LoadArgument", "Call Of", "LoadArrayElement", "BranchIfTrue", "LoadLocal", "Call Of", "LoadObject", "StoreLocal",
                "LoadLocal", "LoadArgument", "BranchIfLessThanSigned", "Branch"],
            code.Code.Select(static instruction => instruction.Operation + (instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: var name } ? " " + name : "")));
        // To the test, out of the loop, back to its start, and past its end.
        Assert.Equal([RenumberedInstructions.Local(14).Offset, 50, RenumberedInstructions.Local(2).Offset, 32],
            code.Code.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>().Select(static target => target.Offset));
        // Each reports its own line, a mark that of what it marks.
        Assert.Equal([100, 101, 102, 103, 100, 100, 104, 105, 106, 107, 107, 108, 109, 110, 111], code.Code.Skip(2).SkipLast(1).Select(static instruction => instruction.SequencePointOffset ?? -1));
    }

    // What a match reads as it leaves the loop keeps its checks.
    [Theory]
    [InlineData(20, 0)]
    [InlineData(24, 0)]
    [InlineData(25, 1)]
    [InlineData(27, 1)]
    [InlineData(28, 2)]
    public void OnlyElementsReadBeforeAreMarked(int readTo, int marks) =>
        Assert.Equal(marks, Emit(readTo).Code.Count(static instruction => instruction.Operand is CilOperand.MethodInstance));

    private static ElementwiseVectorCode Emit(int readTo)
    {
        var code = new ElementwiseVectorCode(new Named(), CliValueKind.I4, ImmutableArray.CreateBuilder<CliValueKind>(), ImmutableArray.CreateBuilder<CliTypeIdentity>(), counter: 0);
        code.Constant(9);
        CilInstruction[] loop =
        [
            Arg(0), I(CilOperation.Nop), Local(0), I(CilOperation.Nop), new(0, 0, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(I4)),
            To(CilOperation.BranchIfTrue, 50),
            Local(3), new(0, 0, CilOperation.LoadObject, new CilOperand.TypeIdentity(I4)), Store(1),
            Local(0), Arg(1), To(CilOperation.BranchIfLessThanSigned, 20),
        ];

        new RemainingIterationsEmitter(new Named(), new ElementIndexMarker(new Named()), new ValueStartFinder(new StackEffectResolver(new NoCalls())))
            .Emit(code, new LoopRepetition([.. loop.Select(static (instruction, index) => instruction with { Offset = 20 + index, NextOffset = 21 + index, SequencePointOffset = 100 + index })], Test: 9), readTo);
        return code;
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    private sealed class Named : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            var assembly = new AssemblyIdentity("fixture");
            var signature = MethodSignatureModel.Create(lane);
            return new(new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), method.Name, true, signature, 1), lane, [], signature);
        }
    }
}
