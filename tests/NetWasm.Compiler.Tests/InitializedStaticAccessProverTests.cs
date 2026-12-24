// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// A static field access finds its type initialized where an access of the same type ran before it on every path: an
// earlier one in its block, or one in a block that dominates it. An access after only one arm's access, an access of
// another type and an access in a handler keep their checks.
public sealed class InitializedStaticAccessProverTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly EntityKey A = new(Assembly, 0x02000001);
    private static readonly EntityKey B = new(Assembly, 0x02000002);
    private static readonly EntityKey C = new(Assembly, 0x02000003);
    private static readonly CilOperand A1 = new CilOperand.Entity(new(Assembly, 0x04000001));
    private static readonly CilOperand A2 = new CilOperand.Entity(new(Assembly, 0x04000002));
    private static readonly CilOperand B1 = new CilOperand.Entity(new(Assembly, 0x04000003));
    private static readonly CilOperand C1 = new CilOperand.Entity(new(Assembly, 0x04000004));

    [Fact]
    public void AnAccessInTheSameBlockOrADominatingBlockCovers()
    {
        // A.1; A.2; B.1; if (arg) { C.1; A.1 } C.1; ret
        var body = Body(
            I(0, CilOperation.LoadStaticField, A1), I(1, CilOperation.Pop),
            I(2, CilOperation.LoadStaticField, A2), I(3, CilOperation.Pop),
            I(4, CilOperation.LoadStaticField, B1), I(5, CilOperation.Pop),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)), I(7, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(12)),
            I(8, CilOperation.LoadStaticField, C1), I(9, CilOperation.Pop),
            I(10, CilOperation.LoadStaticFieldAddress, A1), I(11, CilOperation.Pop),
            I(12, CilOperation.LoadStaticField, C1), I(13, CilOperation.Pop),
            I(14, CilOperation.Return));

        var proven = Prover().Rewrite(body);

        Assert.True(proven.ArrayBoundsProof!.Describes(body.Instructions, body.Locals, body.LocalSignatureTypes));
        Assert.Equal([2, 10], proven.ArrayBoundsProof.InitializedOffsets.Order());
        Assert.Same(body, Prover(enabled: false).Rewrite(body));
    }

    // A handler runs after its protected block threw, perhaps from the type's own initializer, so each of its accesses
    // checks (and throws) again; and a type accessed once has nothing to prove.
    [Fact]
    public void NothingReachesAHandler()
    {
        // try { A.1; leave 7 } catch { pop; A.1; leave 7 } B.1; ret
        var body = Body(
            I(0, CilOperation.LoadStaticField, A1), I(1, CilOperation.Pop), I(2, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.Pop), I(4, CilOperation.LoadStaticField, A1), I(5, CilOperation.Pop),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.LoadStaticField, B1), I(8, CilOperation.Pop), I(9, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 3, 4, B, null)],
        };

        Assert.Same(body, Prover().Rewrite(body));
    }

    // try { A.1; leave 7 } catch { pop; leave 7 } A.1; ret: the protected A.1 may have thrown from A's initializer into
    // the handler, after which the second A.1 must throw again, so the try's access covers nothing after it either.
    [Fact]
    public void AnAccessAfterAHandlerChecksAgain()
    {
        var body = Body(
            I(0, CilOperation.LoadStaticField, A1), I(1, CilOperation.Pop), I(2, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.Pop), I(4, CilOperation.Nop), I(5, CilOperation.Nop),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.LoadStaticField, A1), I(8, CilOperation.Pop), I(9, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 3, 4, B, null)],
        };

        Assert.Same(body, Prover().Rewrite(body));
    }

    // A proof that describes the body keeps what it proved and gains the initialized accesses; one made for other
    // instructions is replaced.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheProofJoinsOneThatDescribesTheBody(bool describes)
    {
        var body = Body(
            I(0, CilOperation.LoadStaticField, A1), I(1, CilOperation.Pop),
            I(2, CilOperation.LoadStaticField, A2), I(3, CilOperation.Pop), I(4, CilOperation.Return));
        var earlier = new ArrayBoundsProof(describes ? body.Instructions : [I(0, CilOperation.Return)], body.Locals,
            body.LocalSignatureTypes, [1])
        {
            NonNullOffsets = [3],
        };

        var proven = Prover().Rewrite(body with { ArrayBoundsProof = earlier }).ArrayBoundsProof!;

        Assert.True(proven.Describes(body.Instructions, body.Locals, body.LocalSignatureTypes));
        Assert.Equal([2], proven.InitializedOffsets.Order());
        Assert.Equal(describes, proven.AccessOffsets.SetEquals([1]));
        Assert.Equal(describes, !proven.AccessOffsets.IsEmpty);
        Assert.Equal(describes, proven.NonNullOffsets.SetEquals([3]));
        Assert.Equal(describes, !proven.NonNullOffsets.IsEmpty);
    }

    // A.1; B.1; C.1; ret: no type is accessed twice, so no access can cover another.
    [Fact]
    public void TypesAccessedOnceHaveNothingToProve()
    {
        var body = Body(
            I(0, CilOperation.LoadStaticField, A1), I(1, CilOperation.Pop), I(2, CilOperation.LoadStaticField, B1),
            I(3, CilOperation.Pop), I(4, CilOperation.LoadStaticField, C1), I(5, CilOperation.Pop), I(6, CilOperation.Return));

        Assert.Same(body, Prover().Rewrite(body));
    }

    // The settings turn the proof on only where class-init checks move to the entry and ahead of loops.
    [Theory]
    [InlineData(StaticInitializationHoistingPolicy.MethodEntry, true)]
    [InlineData(StaticInitializationHoistingPolicy.Disabled, false)]
    public void TheSettingsTurnItOnWhereChecksMoveToTheEntry(StaticInitializationHoistingPolicy policy, bool proves)
    {
        var body = Body(
            I(0, CilOperation.LoadStaticField, A1), I(1, CilOperation.Pop), I(2, CilOperation.LoadStaticField, A1),
            I(3, CilOperation.Pop), I(4, CilOperation.Return));
        var settings = new WasmOptimizationSettings(
            NetWasm.Compiler.ComponentModel.FinalWasmOptimization.O3,
            ManagedOptimizationMode.Speed,
            WasmInlineAnnotationSelection.Preserve,
            WasmInlineAnnotationSelection.Preserve) with
        {
            StaticInitializationHoisting = policy,
        };
        var prover = InitializedStaticAccessProver.Create(new ControlFlowGraphBuilderFactory().Create(),
            new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), Accesses, Owners, settings);

        Assert.Equal(proves, !ReferenceEquals(body, prover.Rewrite(body)));
    }

    [Fact]
    public void ItNeedsEachCollaborator()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        Assert.Equal("graphs", Assert.Throws<ArgumentNullException>(() => new InitializedStaticAccessProver(null!, dominance, Accesses, Owners, true)).ParamName);
        Assert.Equal("dominance", Assert.Throws<ArgumentNullException>(() => new InitializedStaticAccessProver(graphs, null!, Accesses, Owners, true)).ParamName);
        Assert.Equal("accesses", Assert.Throws<ArgumentNullException>(() => new InitializedStaticAccessProver(graphs, dominance, null!, Owners, true)).ParamName);
        Assert.Equal("owners", Assert.Throws<ArgumentNullException>(() => new InitializedStaticAccessProver(graphs, dominance, Accesses, null!, true)).ParamName);
        Assert.Throws<ArgumentNullException>(() => Prover().Rewrite(null!));
    }

    private static InitializedStaticAccessProver Prover(bool enabled = true) =>
        new(new ControlFlowGraphBuilderFactory().Create(), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            Accesses, Owners, enabled);

    private static readonly StaticFieldAccessClassifier Accesses = new();
    private static readonly StaticFieldOwnerReader Owners = new(new Fields());

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000001), C, "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, [CliValueKind.I4]), 1), 2, [], [.. instructions]);

    // A has two fields, B and C one each.
    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, key.MetadataToken switch { 0x04000001 or 0x04000002 => A, 0x04000003 => B, _ => C }, "F", CliValueKind.I4, true)
            {
                SignatureType = CliTypeIdentity.Primitive("i4", CliValueKind.I4),
            };
    }
}
