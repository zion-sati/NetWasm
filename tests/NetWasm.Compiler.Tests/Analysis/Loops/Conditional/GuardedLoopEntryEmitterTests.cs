// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// What the entry tests of whole array loops do runs on desktop in ConditionalLoopVectorizerTests.
public sealed class GuardedLoopEntryEmitterTests
{
    // A span's elements are tested for address 0 once, unless a test ahead of a loop around this one covered them all.
    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 0)]
    public void AddressesAlreadyTestedAreNotTestedAgain(bool left, bool right, int tests)
    {
        var kinds = ImmutableArray.CreateBuilder<CliValueKind>();
        kinds.Add(CliValueKind.I4);
        var types = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        types.Add(I4);
        var code = new ElementwiseVectorCode(new Methods(), CliValueKind.I4, kinds, types, 0);
        var loop = new ConditionalLoop(9, new ElementwiseLoopHeader(0, [], [Arg(End)], []), LoopPreparation.None);

        new GuardedLoopEntryEmitter().Emit(
            code, loop, new GuardedBody([new(default, false, Item(0, left), Item(1, right))], [], [], [], [], CliValueKind.I4, 0, []), new CilOperand.BranchTarget(9));

        Assert.Equal(tests, code.Code.Count(static instruction => instruction.Operation == CilOperation.DivideUnsigned));
        // The count and the counter are tested either way.
        Assert.Contains(code.Code, static instruction => instruction.Operation == CilOperation.BranchIfLessThanSigned);
        Assert.Contains(code.Code, static instruction => instruction.Operation == CilOperation.BranchIfGreaterThanOrEqualSigned);
    }

    private static Element Item(int offset, bool nonZero) => new(Arg(0), offset, I4, Span: new(I(CilOperation.Call), null, nonZero));

    private sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            var assembly = new AssemblyIdentity("fixture");
            var signature = MethodSignatureModel.Create(lane);
            return new(new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), method.Name, true, signature, 1), lane, [], signature);
        }
    }
}
