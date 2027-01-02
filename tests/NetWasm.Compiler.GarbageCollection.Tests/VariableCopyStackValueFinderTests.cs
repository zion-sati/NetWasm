// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// The finder over in-memory bodies whose stated stacks it follows: a slot holds a copy of the variable an ldloc or ldarg
// earlier in the block pushed, and a dup of it too, until the variable is stored to.
public sealed class VariableCopyStackValueFinderTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;

    private static readonly AssemblyIdentity Assembly = new("NullStack");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Tests", "Owner", false);
    private static readonly CilOperand None = new CilOperand.None();
    private static readonly MethodInstanceModel Constructor = new(
        new MethodDefinitionModel(new EntityKey(Assembly, 0x06000002), new EntityKey(Assembly, 0x02000001), ".ctor", false,
            MethodSignatureModel.Create(CliValueKind.Void, Reference, Reference), 1), Owner, [],
        MethodSignatureModel.Create(CliValueKind.Void, Reference, Reference));

    private static readonly CilOperand Call = new CilOperand.MethodInstance(Constructor);
    private static readonly RootSource Local = new(RootSourceKind.Local, 1);
    private static readonly RootSource Argument = new(RootSourceKind.Argument, 0);

    private static CilOperand.Index Index(int index) => new(index);

    // ldloc.1; ldarg.0; dup; newobj.
    [Fact]
    public void LoadsAndADupOfOneAreCopies()
    {
        var body = Body([(CilOperation.LoadLocal, Index(1)), (CilOperation.LoadArgument, Index(0)), (CilOperation.Duplicate, None),
            (CilOperation.NewObject, Call), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Reference], [Reference, Reference, Reference], [Reference, Reference]]);

        var found = new VariableCopyStackValueFinder().Find(body, new HashSet<int> { 3 })[3];

        Assert.Equal([(0, Local), (1, Argument), (2, Argument)], found.OrderBy(static copy => copy.Key).Select(static copy => (copy.Key, copy.Value)));
    }

    // ldloc.1; ldarg.0; ldnull; a store of the null; newobj: the variable stored to holds another value than its copy.
    [Theory]
    [InlineData(CilOperation.StoreLocal, 1, 1)]
    [InlineData(CilOperation.StoreArgument, 0, 0)]
    [InlineData(CilOperation.StoreLocal, 0, -1)]
    public void AStoreToTheVariableLeavesNoCopyOfIt(CilOperation store, int index, int left)
    {
        var body = Body([(CilOperation.LoadLocal, Index(1)), (CilOperation.LoadArgument, Index(0)), (CilOperation.LoadNull, None),
            (store, Index(index)), (CilOperation.NewObject, Call), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Reference], [Reference, Reference, Reference], [Reference, Reference], [Reference]]);

        var found = new VariableCopyStackValueFinder().Find(body, new HashSet<int> { 4 })[4];

        Assert.Equal(left < 0 ? [0, 1] : [left], found.Keys.Order());
    }

    // What holds a variable's address stores to it without a stloc or starg.
    [Theory]
    [InlineData(CilOperation.LoadLocalAddress, 1, 1)]
    [InlineData(CilOperation.LoadArgumentAddress, 0, 0)]
    public void AVariableWhoseAddressIsTakenIsNotCopied(CilOperation address, int index, int left)
    {
        var body = Body([(address, Index(index)), (CilOperation.Pop, None), (CilOperation.LoadLocal, Index(1)),
            (CilOperation.LoadArgument, Index(0)), (CilOperation.NewObject, Call), (CilOperation.Return, None)],
            [[], [CliValueKind.ManagedAddress], [], [Reference], [Reference, Reference], [Reference]]);

        Assert.Equal([left], new VariableCopyStackValueFinder().Find(body, new HashSet<int> { 4 })[4].Keys);
    }

    // Past a call, across a branch and where the stated stack is not the followed one, nothing is known.
    [Theory]
    [InlineData("call")]
    [InlineData("block")]
    [InlineData("stack")]
    public void NothingIsKnownWhereTheStackIsNotFollowed(string where)
    {
        var body = where switch
        {
            "call" => Body([(CilOperation.LoadLocal, Index(1)), (CilOperation.LoadLocal, Index(1)), (CilOperation.Call, Call),
                (CilOperation.NewObject, Call), (CilOperation.Return, None)], [[], [Reference], [Reference, Reference], [Reference], [Reference]]),
            "block" => Body([(CilOperation.LoadLocal, Index(1)), (CilOperation.Branch, new CilOperand.BranchTarget(3)),
                (CilOperation.LoadNull, None), (CilOperation.NewObject, Call), (CilOperation.Return, None)],
                [[], [Reference], default, [Reference], [Reference]]),
            _ => Body([(CilOperation.LoadLocal, Index(1)), (CilOperation.Nop, None), (CilOperation.Nop, None),
                (CilOperation.NewObject, Call), (CilOperation.Return, None)], [[], [Reference], [Reference], [Reference, Reference], [Reference]]),
        };

        Assert.Empty(new VariableCopyStackValueFinder().Find(body, new HashSet<int> { 3 }));
    }

    [Fact]
    public void OnlyTheInstructionsAskedAboutAreAnswered()
    {
        var body = Body([(CilOperation.LoadLocal, Index(1)), (CilOperation.NewObject, Call), (CilOperation.Return, None)],
            [[], [Reference], [Reference]]);
        var finder = new VariableCopyStackValueFinder();

        Assert.Empty(finder.Find(body, new HashSet<int>()));
        Assert.Empty(finder.Find(body, new HashSet<int> { 0 }));
        Assert.Equal([1], finder.Find(body, new HashSet<int> { 0, 1 }).Keys);
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, null!));
    }

    private static ManagedMethodBody Body((CilOperation Operation, CilOperand Operand)[] code, ImmutableArray<CliValueKind>[] stacks)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, Reference);
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001),
            "Run", true, signature, 1);
        var instance = new MethodInstanceModel(definition, Owner, [], signature);
        var body = new CilMethodBody(definition, 4, [Reference, Reference],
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
