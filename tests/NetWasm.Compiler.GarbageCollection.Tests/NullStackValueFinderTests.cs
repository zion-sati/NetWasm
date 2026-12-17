// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// The finder over in-memory bodies whose stated stacks it follows: a slot an ldnull filled earlier in the block holds
// null, a dup of it too; nothing is known past a call, across blocks, or where the stated stack is not the followed one.
public sealed class NullStackValueFinderTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;

    private static readonly AssemblyIdentity Assembly = new("NullStack");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Tests", "Owner", false);
    private static readonly CilOperand None = new CilOperand.None();
    private static readonly MethodInstanceModel Constructor = new(
        new MethodDefinitionModel(new EntityKey(Assembly, 0x06000002), new EntityKey(Assembly, 0x02000001), ".ctor", false,
            MethodSignatureModel.Create(CliValueKind.Void, Reference, Reference), 1), Owner, [],
        MethodSignatureModel.Create(CliValueKind.Void, Reference, Reference));

    // ldarg.0; ldnull; dup; newobj: the two slots above the argument hold null when newobj starts.
    [Fact]
    public void NullsAnLdnullPushedAndADupCopiedReachTheInstruction()
    {
        var body = Body([(CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadNull, None),
            (CilOperation.Duplicate, None), (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)),
            (CilOperation.Return, None)],
            [[], [Reference], [Reference, Reference], [Reference, Reference, Reference], [Reference, Reference]]);

        var found = new NullStackValueFinder().Find(body, new HashSet<int> { 3 });

        Assert.Equal([1, 2], found[3].Order());
    }

    // ldnull; call; ldnull; newobj: what the call left is not known, so only the second null is.
    [Fact]
    public void NothingOnTheStackIsKnownPastACall()
    {
        var body = Body([(CilOperation.LoadNull, None), (CilOperation.Call, new CilOperand.MethodInstance(Constructor)),
            (CilOperation.LoadNull, None), (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)),
            (CilOperation.Return, None)],
            [[], [Reference], [Reference], [Reference, Reference], [Reference]]);

        var found = new NullStackValueFinder().Find(body, new HashSet<int> { 3 });

        Assert.Equal([1], found[3].Order());
    }

    // ldnull; ldnull; newobj, with newobj's stack stated deeper than the followed one: the finder starts again at the
    // stated depth, knowing nothing.
    [Fact]
    public void AStatedStackUnlikeTheFollowedOneForgetsIt()
    {
        var body = Body([(CilOperation.LoadNull, None), (CilOperation.LoadNull, None),
            (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Reference, Reference], [Reference]]);

        Assert.Empty(new NullStackValueFinder().Find(body, new HashSet<int> { 2 }));
    }

    // ldnull; br 2; ldnull (unreachable); 3 newobj: the null from the first block is not known in the block a branch
    // starts, and an instruction with no stated stack ends what the finder follows in its block.
    [Fact]
    public void ANullIsNotKnownAcrossBlocks()
    {
        var body = Body([(CilOperation.LoadNull, None), (CilOperation.Branch, new CilOperand.BranchTarget(3)),
            (CilOperation.LoadNull, None), (CilOperation.LoadNull, None),
            (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.Return, None)],
            [[], [Reference], default, [Reference], [Reference, Reference], [Reference]]);

        var found = new NullStackValueFinder().Find(body, new HashSet<int> { 4 });

        Assert.Equal([1], found[4].Order());
    }

    // Only the instructions asked about are answered; none asked about answers nothing; neither input may be null.
    [Fact]
    public void OnlyTheInstructionsAskedAboutAreAnswered()
    {
        var body = Body([(CilOperation.LoadNull, None), (CilOperation.LoadNull, None),
            (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Reference], [Reference]]);
        var finder = new NullStackValueFinder();

        Assert.Empty(finder.Find(body, new HashSet<int>()));
        Assert.Empty(finder.Find(body, new HashSet<int> { 0 }));
        Assert.Equal([2], finder.Find(body, new HashSet<int> { 0, 2 }).Keys);
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, null!));
    }

    private static ManagedMethodBody Body((CilOperation Operation, CilOperand Operand)[] code, ImmutableArray<CliValueKind>[] stacks)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, Reference);
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001),
            "Run", true, signature, 1);
        var instance = new MethodInstanceModel(definition, Owner, [], signature);
        var body = new CilMethodBody(definition, 4, [],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = instance,
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new ManagedMethodBody(instance, new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            stacks.Select((stack, offset) => (stack, offset)).Where(entry => !entry.stack.IsDefault)
                .ToImmutableDictionary(entry => entry.offset, entry => entry.stack)));
    }
}
