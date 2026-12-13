// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class UnmatchedTypeTestProgramReducerTests
{
    private static readonly CliTypeIdentity Target = CliTypeIdentity.Named(Assembly, "Fixture", "Target", false);

    private static readonly CliTypeIdentity Allocated = CliTypeIdentity.Named(Assembly, "Fixture", "Allocated", false);

    // An isinst whose site matches no allocated type pops its value and reads null, and the fold then removes what only
    // a passing test reaches, whether the result is branched on at once or through a local, as `x is T t` compiles.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUnmatchedIsInstanceReadsNullAndItsPassingArmGoes(bool throughLocal)
    {
        var managed = Managed(throughLocal
            ?
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(1, CilOperation.IsInstance, new CilOperand.TypeIdentity(Target)),
                Instruction(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
                Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(0)),
                Instruction(4, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
                Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                Instruction(6, CilOperation.Return),
                Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                Instruction(8, CilOperation.Return),
            ]
            :
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(1, CilOperation.IsInstance, new CilOperand.TypeIdentity(Target)),
                Instruction(2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
                Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                Instruction(4, CilOperation.Return),
                Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                Instruction(6, CilOperation.Return),
            ]);
        var fold = new MethodSpecializer([ConstantBranchFoldingFactory.Create(new ControlFlowGraphBuilderFactory().Create())]);

        var unfolded = Assert.Single(new UnmatchedTypeTestProgramReducer(new Unchanged()).Reduce(
            Program(managed, matching: []), ReachabilityRoots.Empty)).Value;
        var folded = Assert.Single(new UnmatchedTypeTestProgramReducer(fold).Reduce(
            Program(managed, matching: []), ReachabilityRoots.Empty)).Value;

        Assert.Equal([CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadNull],
            unfolded.Instructions.Take(3).Select(static instruction => instruction.Operation));
        Assert.DoesNotContain(folded.Instructions, static instruction => instruction.Operand == new CilOperand.ConstantI4(1));
        Assert.Contains(folded.Instructions, static instruction => instruction.Operand == new CilOperand.ConstantI4(2));
    }

    // A test an allocated type passes, a castclass, which lets null through to the code after it, and an isinst the
    // program planned no site for all stay as they are.
    [Theory]
    [InlineData(CilOperation.IsInstance, true, true)]
    [InlineData(CilOperation.CastClass, false, true)]
    [InlineData(CilOperation.IsInstance, false, false)]
    public void OtherTestsStay(CilOperation operation, bool matched, bool planned)
    {
        var managed = Managed(
        [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, operation, new CilOperand.TypeIdentity(Target)),
            Instruction(2, CilOperation.Return),
        ]);
        var program = Program(managed, matching: matched ? [Allocated] : []);
        if (!planned) program = program with { TypeTestSites = ImmutableDictionary<string, TypeTestSiteModel>.Empty };

        Assert.Empty(new UnmatchedTypeTestProgramReducer(new Unchanged()).Reduce(program, ReachabilityRoots.Empty));
    }

    private static ManagedMethodBody Managed(CilInstruction[] instructions)
    {
        var method = Method();
        var body = new CilMethodBody(method.Definition, 4, [], [.. instructions])
        {
            MethodInstance = method,
            LocalSignatureTypes = [Target],
        };
        return new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private static ReachableProgram Program(ManagedMethodBody managed, ImmutableArray<CliTypeIdentity> matching)
    {
        var site = new TypeTestSiteModel(managed.Method.CanonicalName, 1, Target, matching);
        return ConstantArgumentProgramReducerTests.Program(managed) with
        {
            AllocatedTypes = [Allocated],
            TypeTestSites = ImmutableDictionary<string, TypeTestSiteModel>.Empty.Add(site.Key, site),
        };
    }

    private sealed class Unchanged : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
