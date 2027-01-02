// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.NonNullBlocks;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.Constants.NonNullTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants.NonNullBlocks;

public sealed class NonNullBlockReaderTests
{
    private static readonly BoxedStructReader Boxes = new(new NullableTypeResolver());
    private readonly Needs _needs = new();

    private NonNullBlockReader Reader() => new(new Calls(), new StackEffectResolver(new Calls()), _needs, Boxes);

    // Reads the entry block of a body from nothing known, following every reference local not listed.
    private (NonNullBlockOutcome Outcome, NonNullBody Body) Read((CilOperation Operation, CilOperand? Operand)[] code,
        CliTypeIdentity[]? locals = null, CliTypeIdentity[]? parameters = null, int[]? unfollowed = null, int[]? arguments = null,
        ImmutableHashSet<string>?[]? stack = null, CliTypeIdentity? returns = null)
    {
        var method = Body(Method(1, returns ?? NonNullTestSupport.Void, parameters), code, locals);
        var graph = method.ControlFlow.Graph;
        var kinds = graph.MethodBody.Locals;
        var values = new BlockLocalValues<ImmutableHashSet<string>?>(graph.Blocks, kinds.Length + (parameters?.Length ?? 0),
            variable => variable >= kinds.Length || kinds[variable] == CliValueKind.ManagedReference,
            instruction => BlockLocalValues<ImmutableHashSet<string>?>.VariableAccess(instruction, kinds.Length));
        var body = new NonNullBody(method, ImmutableDictionary<string, DispatchCallSiteModel>.Empty, values,
            new([.. unfollowed ?? []], [.. arguments ?? []]));
        var entry = new NonNullBlockEntry(stack ?? [], LocalValueTrie<ImmutableHashSet<string>?>.Empty(values.Crossing));
        return (Reader().Read(body, graph.Entry.Index, entry), body);
    }

    // What the stack holds where the block goes on: a set's one name, "" for a reference needing nothing, "?" where null.
    private static string[] Stack(NonNullBlockOutcome outcome) =>
        [.. outcome.Exit!.Stack.Select(static needs => needs is null ? "?" : string.Join(",", needs))];

    private static (CilOperation, CilOperand?) Op(CilOperation operation, CilOperand? operand = null) => (operation, operand);

    private static (CilOperation, CilOperand?) Field(CilOperation operation, CliValueKind kind, bool isStatic)
    {
        var type = CliTypeIdentity.FromStackKind(kind);
        return (operation, new CilOperand.FieldInstance(new(
            new FieldDefinitionModel(new(Assembly, 0x04000002), new(Assembly, 0x02000001), "f", kind, isStatic), Owner, type)));
    }

    [Fact]
    public void NewObjectsArraysAndLiteralsAreNotNullAndAStructOrNullMayBe()
    {
        var (outcome, _) = Read([New(Owner), New(Pair), Null(), Op(CilOperation.LoadString, new CilOperand.UserString("s")),
            Int(1), Op(CilOperation.NewArray, new CilOperand.TypeIdentity(NonNullTestSupport.Int32)), Op(CilOperation.Nop),
            Op(CilOperation.CastClass, new CilOperand.TypeIdentity(Owner)), Branch(CilOperation.Branch, 9),
            Pop(), Pop(), Pop(), Pop(), Pop(), Ret()]);

        Assert.Equal(["", "?", "?", "", ""], Stack(outcome));
        Assert.Null(outcome.TestedExit);
        Assert.Equal(-1, outcome.TestedSuccessor);
        Assert.False(outcome.Returns);
    }

    // A nullable's box is null where it has no value.
    [Fact]
    public void ABoxedStructIsNotNullAndABoxedNullableMayBe()
    {
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Pair]);
        var (outcome, _) = Read([Op(CilOperation.LoadLocal, new CilOperand.Index(0)), Op(CilOperation.Box, new CilOperand.TypeIdentity(Pair)),
            Op(CilOperation.LoadLocal, new CilOperand.Index(1)), Op(CilOperation.Box, new CilOperand.TypeIdentity(nullable)),
            Branch(CilOperation.Branch, 5), Pop(), Pop(), Ret()], locals: [Pair, nullable]);

        Assert.Equal(["", "?"], Stack(outcome));
    }

    [Fact]
    public void ACallLeavesWhatItsResultNeeds()
    {
        var (outcome, _) = Read([New(Owner), Call(Method(2, returns: NonNullTestSupport.Void, parameters: [NonNullTestSupport.Object])), Int(1),
            Call(Method(3, parameters: [NonNullTestSupport.Int32])), Branch(CilOperation.Branch, 5), Pop(), Ret()]);

        Assert.Equal(["call"], Stack(outcome));
        Assert.Contains("0x06000003", Assert.Single(_needs.Asked), StringComparison.Ordinal);
    }

    [Fact]
    public void ACallAndATypeReadOnAReferenceNotNullAreRecorded()
    {
        var read = Op(CilOperation.GetObjectType);
        var call = Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Method(2, NonNullTestSupport.Void, isStatic: false)));
        var (outcome, _) = Read([New(Owner), read, Pop(), Null(), read, Pop(), New(Owner), call, Null(), call, Ret()]);

        Assert.Equal([1, 7], outcome.ProvenReceivers!);
    }

    // A delegate over an instance method throws when its target is null.
    [Fact]
    public void ANewDelegatesTargetIsRecordedWhereItIsNotNull()
    {
        var address = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
        var function = Op(CilOperation.LoadFunction, new CilOperand.MethodInstance(Method(2)));
        var delegateMade = New(Owner, [NonNullTestSupport.Object, address]);
        var (outcome, _) = Read([New(Owner), function, delegateMade, Null(), function, delegateMade, New(Owner), New(Owner),
            New(Owner, [NonNullTestSupport.Object, NonNullTestSupport.Object]), Pop(), Pop(), Pop(), Ret()]);

        Assert.Equal([2], outcome.ProvenReceivers!);
    }

    [Fact]
    public void AnArgumentNoCallerPassesNullIsNotNullAndAnotherMayBe()
    {
        var (outcome, _) = Read([Arg(0), Arg(1), Branch(CilOperation.Branch, 3), Pop(), Pop(), Ret()],
            parameters: [NonNullTestSupport.Object, NonNullTestSupport.Object], arguments: [0]);

        Assert.Equal(["", "?"], Stack(outcome));
    }

    // The arguments are numbered after the one local.
    [Fact]
    public void AnArgumentHoldsWhatItIsGivenAndAnUnfollowedOneNothing()
    {
        (CilOperation, CilOperand?) Store(int argument) => Op(CilOperation.StoreArgument, new CilOperand.Index(argument));
        var (outcome, body) = Read(
            [New(Owner), Store(0), New(Owner), Store(1), Null(), StoreLocal(0), Arg(0), Arg(1), Branch(CilOperation.Branch, 9), Pop(), Pop(), Arg(0), Pop(), LoadLocal(0), Pop(), Ret()],
            locals: [NonNullTestSupport.Object], parameters: [NonNullTestSupport.Object, NonNullTestSupport.Object], unfollowed: [2]);

        Assert.Equal(["", "?"], Stack(outcome));
        Assert.Empty(body.Values.Read(outcome.Exit!.Locals, 1)!);
        Assert.Null(body.Values.Read(outcome.Exit.Locals, 0));
    }

    [Fact]
    public void AFieldsLoadNeedsTheFieldAndItsStoreIsRecorded()
    {
        var (outcome, _) = Read([Field(CilOperation.LoadStaticField, CliValueKind.ManagedReference, true),
            Field(CilOperation.LoadField, CliValueKind.ManagedReference, false),
            Field(CilOperation.StoreStaticField, CliValueKind.ManagedReference, true),
            New(Owner), New(Owner), Field(CilOperation.StoreField, CliValueKind.ManagedReference, false),
            Field(CilOperation.LoadStaticField, CliValueKind.I4, true), Branch(CilOperation.Branch, 8), Pop(), Ret()]);

        Assert.Equal(["?"], Stack(outcome));
        Assert.Equal([2, 5], outcome.FieldStores.Select(static store => store.Offset).ToArray());
        Assert.Equal(["field"], outcome.FieldStores[0].Needs!);
        Assert.Empty(outcome.FieldStores[1].Needs!);
    }

    [Fact]
    public void AStoreOfAValueAndALoadThatEndsItsBlockAreNotFollowed()
    {
        // The int stored leaves no record; the reference load is its block's last instruction, as a loop starts after it.
        var (outcome, _) = Read([Int(1), Field(CilOperation.StoreStaticField, CliValueKind.I4, true), Load(),
            Pop(), Load(), Int(1), Branch(CilOperation.BranchIfTrue, 3), Pop(), Ret()]);

        Assert.Empty(outcome.FieldStores);
        Assert.Equal(["?"], Stack(outcome));
        Assert.False(outcome.Returns);
    }

    [Fact]
    public void ALocalHoldsWhatItWasGivenAndAnUnfollowedOneNothing()
    {
        var (outcome, body) = Read(
            [New(Owner), StoreLocal(0), New(Owner), StoreLocal(1), LoadLocal(0), Dup(), Pop(), Pop(), LoadLocal(1), LoadLocal(2),
                LoadLocal(2), Branch(CilOperation.Branch, 12), LoadLocal(0), Pop(), Pop(), Pop(), Pop(), Ret()],
            locals: [NonNullTestSupport.Object, NonNullTestSupport.Object, NonNullTestSupport.Object], unfollowed: [1]);

        Assert.Equal(["?", "?", "?"], Stack(outcome));
        Assert.Empty(body.Values.Read(outcome.Exit!.Locals, 0)!);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ATestedReferenceIsNotNullOnOneEdge(CilOperation test)
    {
        var (outcome, body) = Read(
            [LoadLocal(0), Dup(), Branch(test, 5), Pop(), Ret(), Pop(), LoadLocal(0), Pop(), Ret()],
            locals: [NonNullTestSupport.Object]);
        var graph = body.Method.ControlFlow.Graph;
        var (taken, notTaken) = graph.GetConditionalTargets(graph.Entry.Index);

        Assert.Equal(test == CilOperation.BranchIfTrue ? taken : notTaken, outcome.TestedSuccessor);
        Assert.Empty(outcome.TestedExit!.Stack[0]!);
        Assert.Empty(body.Values.Read(outcome.TestedExit.Locals, 0)!);
        Assert.Null(outcome.Exit!.Stack[0]);
        Assert.Null(body.Values.Read(outcome.Exit.Locals, 0));
    }

    [Fact]
    public void ATestOfAValueOrOfABranchToTheNextInstructionSaysNothing()
    {
        Assert.Equal(-1, Read([Int(1), Branch(CilOperation.BranchIfTrue, 3), Ret(), Ret()]).Outcome.TestedSuccessor);
        Assert.Equal(-1, Read([Null(), Branch(CilOperation.BranchIfTrue, 2), Ret()]).Outcome.TestedSuccessor);
    }

    [Fact]
    public void AReturnSaysWhatItReturns()
    {
        var returned = Read([New(Owner), Ret()], returns: NonNullTestSupport.Object).Outcome;
        var nothing = Read([Ret()]).Outcome;

        Assert.True(returned.Returns);
        Assert.Empty(returned.Returned!);
        Assert.True(nothing.Returns);
        Assert.Null(nothing.Returned);
    }

    [Fact]
    public void AnyOtherInstructionLeavesWhatStaysBelowItsOperands()
    {
        // add takes two ints above the object and gives one value the flow knows nothing of.
        var (known, _) = Read([New(Owner), Int(1), Int(2), Op(CilOperation.Add), Branch(CilOperation.Branch, 5), Pop(), Pop(), Ret()]);
        // A call that does not resolve has no known effect: the values below the next height less one stay.
        var (unknown, _) = Read([New(Owner), New(Owner), Call(Method(9, name: "Unresolved")),
            Branch(CilOperation.Branch, 4), Pop(), Pop(), Pop(), Ret()]);
        // A comparing branch takes its two operands and gives nothing: the check of an element read as a call's argument leaves
        // the call's object below it.
        var (compared, _) = Read([New(Owner), New(Owner), Int(1), Int(2), Branch(CilOperation.BranchIfEqual, 8), Pop(), Pop(),
            Ret(), Pop(), Pop(), Ret()]);

        Assert.Equal(["", "?"], Stack(known));
        Assert.Equal(["", "", "?"], Stack(unknown));
        Assert.Equal(["", ""], Stack(compared));
        Assert.Null(Read([New(Owner), Op(CilOperation.Throw)]).Outcome.Exit);
    }

    [Fact]
    public void AnEntryOfTheWrongHeightIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => Read([Ret()], stack: [null]));

    [Theory]
    [InlineData("calls")]
    [InlineData("effects")]
    [InlineData("needs")]
    [InlineData("boxes")]
    public void CollaboratorsAreRequired(string missing) => Assert.Equal(missing, Assert.Throws<ArgumentNullException>(
        () => new NonNullBlockReader(
            missing == "calls" ? null! : new Calls(),
            missing == "effects" ? null! : new StackEffectResolver(new Calls()),
            missing == "needs" ? null! : _needs,
            missing == "boxes" ? null! : Boxes)).ParamName);

    private sealed class Needs : INonNullNeedsResolver
    {
        public List<string> Asked { get; } = [];

        public ImmutableHashSet<string>? Resolve(MethodInstanceModel caller, ImmutableArray<CilInstruction> block, int position,
            MethodInstanceModel target, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
        {
            Asked.Add(target.CanonicalName);
            return ["call"];
        }

        public ImmutableHashSet<string> Resolve(EntityKey field) => ["field"];
    }
}
