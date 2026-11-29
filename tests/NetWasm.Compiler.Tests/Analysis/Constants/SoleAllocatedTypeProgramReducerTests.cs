// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class SoleAllocatedTypeProgramReducerTests
{
    private static readonly CliTypeIdentity Sole = CliTypeIdentity.Named(Assembly, "Fixture", "Sole", false);

    // GetType of an argument whose static type admits one allocated type names that type, and a comparison with
    // typeof(that type) right after it is the constant true; a comparison a branch enters part way, from a path that may
    // compare another type, stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AComparisonABranchEntersPartWayStays(bool entered)
    {
        var method = Method();
        var body = new CilMethodBody(method.Definition, 4, [],
        [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Sole)),
            Instruction(3, CilOperation.MaterializeType),
            Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(entered ? 3 : 6)),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(7, CilOperation.Return),
        ])
        { MethodInstance = method };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reducer = AsReducer(new SoleAllocatedTypeProgramReducer(new Compatible(), new Unchanged()));

        var result = reducer.Reduce(ConstantArgumentProgramReducerTests.Program(managed) with { AllocatedTypes = [Sole] }, ReachabilityRoots.Empty);

        var instructions = Assert.Single(result).Value.Instructions;
        Assert.Equal(new CilOperand.ExactType(Sole), instructions[1].Operand);
        Assert.Equal(entered ? CilOperation.CompareEqual : CilOperation.LoadInt32, instructions[4].Operation);
        if (!entered) Assert.Equal(new CilOperand.ConstantI4(1), instructions[4].Operand);
    }

    private static IReachableProgramReducer AsReducer(IReachableProgramReducer reducer) => reducer;

    private sealed class Compatible : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(TypeRelationshipCharacteristics.Hierarchy);
    }

    private sealed class Unchanged : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
