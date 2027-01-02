// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

// What each instruction makes of a followed value, seen in the static field Node.Default the body stores its result in.
public sealed class ValueFlowSummarizerTests
{
    private static readonly CliTypeIdentity KindArray = CliTypeIdentity.SzArray(Kind);
    private static readonly CliTypeIdentity KindAddress = CliTypeIdentity.ManagedByReference(Kind);
    private static readonly MethodInstanceModel Any = Method(20, "Any", Program, true, NoResult,
        Kind, Int, AnyObject, KindArray, KindAddress, Callback, Node, Small);

    // Every instruction whose result the walk does not know gives any value: missing one would keep out code that runs
    // (VALUE_SET_REACHABILITY_DESIGN.md, 4.2).
    [Theory]
    [MemberData(nameof(UnknownSources))]
    public void WhatTheWalkDoesNotKnowIsAnyValue(string name, CilInstruction[] value)
    {
        Assert.NotEmpty(name);
        Assert.Equal("any", Stored(value));
    }

    public static TheoryData<string, CilInstruction[]> UnknownSources => new()
    {
        { "product", [Argument(0), Number(2), Op(CilOperation.Multiply)] },
        { "negation", [Argument(0), Op(CilOperation.Negate)] },
        { "sum of two values", [Argument(0), Argument(0), Op(CilOperation.Add)] },
        { "least constant added", [Argument(0), Number(int.MinValue), Op(CilOperation.Add)] },
        { "sum after a byte", [Argument(0), Number(5), Op(CilOperation.Subtract), Byte(), Number(-5), Op(CilOperation.Subtract), Byte()] },
        { "shift", [Argument(0), Number(1), Op(CilOperation.ShiftLeft)] },
        { "unboxed enum", [Argument(2), With(CilOperation.UnboxAny, Kind)] },
        { "array element", [Argument(3), Number(0), With(CilOperation.LoadArrayElement, Kind)] },
        { "array length", [Argument(3), Op(CilOperation.LoadArrayLength), Op(CilOperation.ConvertInt32)] },
        { "through an address", [Argument(4), With(CilOperation.LoadObject, Kind)] },
        { "delegate's result", [Argument(5), Number(1), With(CilOperation.CallVirtual, Invoke)] },
        { "unfollowed argument", [Argument(1)] },
        { "unfollowed field", [Argument(6), With(CilOperation.LoadField, NumberField)] },
        { "default value", [With(CilOperation.DefaultValue, Kind)] },
        { "function pointer's result", [Number(1), Number(0), Op(CilOperation.ConvertNativeInt),
            new(0, 1, CilOperation.CallIndirect, new CilOperand.CallSite(new(Kind, [Kind])))] },
    };

    [Fact]
    public void ALocalOrArgumentWhoseAddressIsTakenHoldsAnyValue()
    {
        Assert.Equal("any", Stored(At(CilOperation.LoadLocalAddress, 0), Op(CilOperation.Pop), At(CilOperation.LoadLocal, 0)));
        Assert.Equal("any", Stored(At(CilOperation.LoadArgumentAddress, 0), Op(CilOperation.Pop), Argument(0)));
        Assert.Equal("{0}", Stored(At(CilOperation.LoadLocal, 0)));
    }

    // An address passed on, stored, returned or left on the stack lets anything be written there; one only a reading
    // member of Object or Enum is called on, or that is dropped, does not.
    [Fact]
    public void AFieldWhoseAddressGoesOnHoldsAnyValue()
    {
        var byAddress = Method(30, "Set", Program, true, NoResult, KindAddress);
        var toString = Method(31, "ToString", AnyObject, false, AnyObject);
        var other = Method(32, "Change", AnyObject, false, NoResult);
        var address = With(CilOperation.LoadStaticFieldAddress, StaticKind);
        Assert.Equal("any", Default(address, With(CilOperation.Call, byAddress)));
        Assert.Equal("any", Default(address, Number(1), With(CilOperation.StoreObject, Kind)));
        Assert.Equal("any", Default(address, At(CilOperation.StoreLocal, 1)));
        Assert.Equal("any", Default(address, Op(CilOperation.ConvertNativeInt), Op(CilOperation.Pop)));
        Assert.Equal("any", Default(address, To(CilOperation.Branch, 2), Op(CilOperation.Pop)));
        Assert.Equal("any", Default(address, With(CilOperation.Constrained, Kind), With(CilOperation.CallVirtual, other)));
        Assert.Equal("{}", Default(address, With(CilOperation.Constrained, Kind), With(CilOperation.CallVirtual, toString), Op(CilOperation.Pop)));
        Assert.Equal("{}", Default(address, Op(CilOperation.Pop)));
        var instance = Flow(Code(Argument(6), With(CilOperation.LoadFieldAddress, KindField), With(CilOperation.Call, byAddress)));
        Assert.Equal("a field whose address is taken", instance.Cause(NodeOf(KindField)));

        static string Default(params CilInstruction[] code) => Values(Flow(Code(code)), StaticKind);
    }

    // The compiler answers attribute queries and method lookups later, by what the program then holds.
    [Fact]
    public void AQueryTheCompilerAnswersLaterGivesAnyValue()
    {
        var core = new AssemblyIdentity(CoreLibrary.Name);
        var attribute = CliTypeIdentity.Named(core, "System", "Attribute", false);
        var member = CliTypeIdentity.Named(core, "System", "Type", false);
        var query = Method(40, "IsDefined", attribute, true, Bool, AnyObject, AnyObject);
        var lookup = Method(41, "GetMethod", member, false, AnyObject, AnyObject, Kind, AnyObject, AnyObject, AnyObject);
        Assert.Equal("any", Stored(Argument(2), Argument(2), With(CilOperation.Call, query)));

        var found = Flow(Code(Argument(2), Argument(2), Number(1), Argument(2), Argument(2), Argument(2), With(CilOperation.CallVirtual, lookup),
            Op(CilOperation.LoadNull), Op(CilOperation.CompareEqual), With(CilOperation.StoreStaticField, StaticKind)), Summarizer(true));
        Assert.Equal("{0-1}", Values(found, StaticKind));
    }

    [Theory]
    [MemberData(nameof(KnownSources))]
    public void AKnownInstructionGivesWhatItGives(string expected, CilInstruction[] value) => Assert.Equal(expected, Stored(value));

    public static TheoryData<string, CilInstruction[]> KnownSources => new()
    {
        { "{5}", [Number(5)] },
        { "{2, 9}", [Argument(0)] },
        { "{1, 8}", [Argument(0), Number(1), Op(CilOperation.Subtract)] },
        { "{3, 10}", [Argument(0), Number(1), Op(CilOperation.Add)] },
        { "{2, 9}", [Argument(0), Op(CilOperation.ConvertInt32)] },
        { "{2, 9}", [Argument(0), Byte()] },
        { "{0-1}", [Argument(0), Number(9), Op(CilOperation.CompareEqual)] },
        { "{0}", [Argument(0), Number(4), Op(CilOperation.CompareEqual)] },
        { "{1}", [Number(4), Argument(0), Op(CilOperation.CompareLessThanSigned), Op(CilOperation.Pop), Number(1)] },
        { "{0-1}", [Argument(1), Argument(1), Op(CilOperation.CompareEqual)] },
        { "{2, 9}", [Argument(0), Op(CilOperation.Duplicate), Op(CilOperation.Pop)] },
        { "{7}", [Number(7), With(CilOperation.Call, Take), Op(CilOperation.Pop), Number(7)] },
        { "{4}", [Number(4), At(CilOperation.StoreLocal, 0), At(CilOperation.LoadLocal, 0)] },
        { "{4}", [Number(4), At(CilOperation.StoreArgument, 0), Argument(0)] },
    };

    // A comparison whose constant comes first reads the other way round.
    [Fact]
    public void AComparisonReadsItsConstantOnEitherSide()
    {
        Assert.Equal("{0-1}", Stored(Argument(0), Number(4), Op(CilOperation.CompareLessThanSigned)));
        Assert.Equal("{0-1}", Stored(Number(4), Argument(0), Op(CilOperation.CompareLessThanSigned)));
        Assert.Equal("{1}", Stored(Number(1), Argument(0), Op(CilOperation.CompareLessThanSigned)));
        Assert.Equal("{0}", Stored(Argument(0), Number(1), Op(CilOperation.CompareLessThanSigned)));
    }

    // A value goes past a branch only where the branch lets it.
    [Fact]
    public void ABranchNarrowsTheValueItTests()
    {
        var body = Code(Argument(0), Number(9), To(CilOperation.BranchIfEqual, 5), Number(0), With(CilOperation.StoreStaticField, StaticKind),
            Argument(0), With(CilOperation.Call, Take), Op(CilOperation.Pop));
        var branch = Assert.IsType<ValueBranch>(Summarizer().Summarize(body).Blocks[0].Branch);
        Assert.Equal(["{0-8, 10-127, others}", "{9}"], branch.Arms.Select(arm => arm.Accepted.ToString()).Order());

        // The first branch leaves only 2 where it does not go, and the later block takes both ways in.
        var narrowed = Code(Argument(0), Number(9), To(CilOperation.BranchIfEqual, 5), Argument(0), With(CilOperation.StoreStaticField, StaticKind),
            Op(CilOperation.Nop));
        Assert.Equal("{2}", Values(Flow(narrowed, given: Arguments(narrowed)), StaticKind));
        // A value on the stack is narrowed too, through the subtraction in front of the test.
        var carried = Code(Argument(0), Op(CilOperation.Duplicate), Number(2), Op(CilOperation.Subtract), To(CilOperation.BranchIfTrue, 7),
            With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return), Op(CilOperation.Pop));
        Assert.Equal("{2}", Values(Flow(carried, given: Arguments(carried)), StaticKind));
    }

    // After arithmetic the walk does not follow, a test says nothing of the value before it.
    [Fact]
    public void ATestAfterUnknownArithmeticNarrowsNothing()
    {
        var body = Code(Argument(0), Op(CilOperation.Duplicate), Op(CilOperation.Negate), To(CilOperation.BranchIfTrue, 6),
            With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return), Op(CilOperation.Pop));
        Assert.Equal("{2, 9}", Values(Flow(body, given: Arguments(body)), StaticKind));
    }

    // The compiler's select gives an arm where the condition can choose it.
    [Theory]
    [InlineData(9, "{3-4}")]
    [InlineData(5, "{4}")]
    public void ASelectGivesTheArmsItsConditionChooses(int compared, string expected) => Assert.Equal(expected,
        Stored(Number(3), Number(4), Argument(0), Number(compared), Op(CilOperation.CompareEqual), Op(CilOperation.Select)));

    // Joined conditions: 5 never arrives, 9 does. Numbers that are not conditions give any number but a zero that is known.
    [Theory]
    [InlineData(CilOperation.BitwiseAnd, 9, 9, "{0-1}")]
    [InlineData(CilOperation.BitwiseAnd, 5, 9, "{0}")]
    [InlineData(CilOperation.BitwiseOr, 5, 9, "{0-1}")]
    [InlineData(CilOperation.BitwiseOr, 5, 5, "{0}")]
    public void JoinedConditionsGiveWhatTheyCan(CilOperation joined, int first, int second, string expected) => Assert.Equal(expected,
        Stored(Argument(0), Number(first), Op(CilOperation.CompareEqual), Argument(0), Number(second), Op(CilOperation.CompareEqual), Op(joined)));

    [Theory]
    [InlineData(CilOperation.BitwiseAnd, 6, "any")]
    [InlineData(CilOperation.BitwiseAnd, 0, "{0}")]
    [InlineData(CilOperation.BitwiseOr, 6, "{1-127, others}")]
    [InlineData(CilOperation.BitwiseOr, 0, "{1-127, others}")]
    public void BitwiseArithmeticTellsOnlyZeroApart(CilOperation operation, int second, string expected) =>
        Assert.Equal(expected, Stored(Argument(0), Number(second), Op(operation)));

    // What is stored in a smaller enum keeps its low bits only, so an integer outside 0 to 127 may become one inside.
    [Fact]
    public void AStoreToASmallerEnumKeepsItsLowBits()
    {
        var field = Field(50, Node, "Small", Small, isStatic: true);
        Assert.Equal("any", Stored(field, Number(300)));
        Assert.Equal("{30}", Stored(field, Number(30)));
        Assert.Equal("{2, 9}", Stored(field, Argument(0)));
        // A constant kept in a small local is still one to compare with, unless it lost bits.
        Assert.Equal("{0}", Stored(StaticKind, Number(4), At(CilOperation.StoreLocal, 2), Argument(0), At(CilOperation.LoadLocal, 2), Op(CilOperation.CompareEqual)));
        Assert.Equal("{0-1}", Stored(StaticKind, Number(300), At(CilOperation.StoreLocal, 2), Argument(0), At(CilOperation.LoadLocal, 2), Op(CilOperation.CompareEqual)));
    }

    // With references followed, null is 0, a box of a struct that may change 2 and another object 1.
    [Theory]
    [MemberData(nameof(References))]
    public void AReferenceIsNullOrAnObject(string expected, CilInstruction[] value)
    {
        var body = Code([.. value, With(CilOperation.StoreStaticField, StaticNext)]);
        var given = (Parameter(6), ValueSet.Of(1));
        Assert.Equal(expected, Values(Flow(body, Summarizer(followsReferences: true), given), StaticNext));
    }

    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(new("Values"), "Test", "Pair", true);
    private static readonly MethodInstanceModel MakePair = Method(60, ".ctor", Pair, false, NoResult);
    private static readonly FieldInstanceModel StaticNext = Field(51, Node, "Root", Node, isStatic: true);

    public static TheoryData<string, CilInstruction[]> References => new()
    {
        { "{0}", [Op(CilOperation.LoadNull)] },
        { "{1}", [new(0, 1, CilOperation.LoadString, new CilOperand.UserString("s"))] },
        { "{1}", [Number(1), With(CilOperation.NewObject, Make)] },
        { "{1}", [Number(1), With(CilOperation.NewArray, Kind)] },
        { "{1}", [Argument(6)] },
        { "{1}", [Argument(6), With(CilOperation.CastClass, Node)] },
        { "{1}", [Argument(6), With(CilOperation.UnboxAny, Node)] },
        { "{0-1}", [Argument(6), With(CilOperation.IsInstance, Leaf)] },
        { "{0}", [Op(CilOperation.LoadNull), With(CilOperation.IsInstance, Leaf)] },
        { "any", [Argument(3), Number(0), Op(CilOperation.LoadArrayElementReference)] },
        { "{1}", [Number(1), With(CilOperation.Box, Kind)] },
        { "{2}", [With(CilOperation.NewObject, MakePair), With(CilOperation.Box, Pair)] },
        { "any", [Argument(3), Number(0), Op(CilOperation.LoadArrayElementReference), With(CilOperation.CastClass, Face)] },
        { "{0-1, 3-127, others}", [Argument(3), Number(0), Op(CilOperation.LoadArrayElementReference), With(CilOperation.CastClass, Node)] },
        { "{0, 2}", [With(CilOperation.NewObject, MakePair), With(CilOperation.Box, Pair), With(CilOperation.IsInstance, Leaf)] },
        { "{1}", [Argument(2), Op(CilOperation.GetObjectType)] },
        { "{1}", [Number(1), With(CilOperation.MaterializeType, Kind)] },
        { "any", [Number(1), Op(CilOperation.MaterializeType)] },
        { "{1}", [Argument(6), With(CilOperation.Box, Node)] },
        { "{0}", [Op(CilOperation.LoadNull), With(CilOperation.Box, Node)] },
    };

    [Fact]
    public void AHandlersExceptionIsAnyReference()
    {
        var body = Body(Any, Locals,
            [new(CilExceptionRegionKind.Catch, 0, 2, 2, 2, null, null) { CatchTypeIdentity = AnyObject }],
            Op(CilOperation.Nop), To(CilOperation.Leave, 4),
            With(CilOperation.StoreStaticField, StaticNext), To(CilOperation.Leave, 4),
            Op(CilOperation.Return));
        Assert.Equal("a handler's exception", Flow(body, Summarizer(followsReferences: true)).Cause(NodeOf(StaticNext)));
    }

    // A handler runs from anywhere in what it guards, so it finds any value the method stores in a local.
    [Fact]
    public void AHandlerFindsEveryValueTheMethodStores()
    {
        var body = Body(Any, Locals,
            [new(CilExceptionRegionKind.Catch, 0, 5, 5, 4, null, null) { CatchTypeIdentity = AnyObject }],
            Number(3), At(CilOperation.StoreLocal, 0), Number(4), At(CilOperation.StoreLocal, 0), To(CilOperation.Leave, 9),
            Op(CilOperation.Pop), At(CilOperation.LoadLocal, 0), With(CilOperation.StoreStaticField, StaticKind), To(CilOperation.Leave, 9),
            Op(CilOperation.Return));
        Assert.Equal("{0, 3-4}", Values(Flow(body), StaticKind));
    }

    // The code after a finally finds what the finally stored.
    [Fact]
    public void TheBlockAfterAFinallyFindsWhatItStores()
    {
        var body = Body(Any, Locals, [new(CilExceptionRegionKind.Finally, 0, 3, 3, 3, null, null)],
            Number(4), At(CilOperation.StoreLocal, 0), To(CilOperation.Leave, 6),
            Number(6), At(CilOperation.StoreLocal, 0), Op(CilOperation.EndFinally),
            At(CilOperation.LoadLocal, 0), With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return));
        Assert.True(Flow(body).Values(NodeOf(StaticKind)).Contains(6));
    }

    // A block that ends with an instruction of unknown effect leaves any value to the next.
    [Fact]
    public void AStackAfterAnUnknownEffectHoldsAnyValueInTheNextBlock()
    {
        var body = Code(Argument(1), To(CilOperation.BranchIfTrue, 4), Number(3), To(CilOperation.Branch, 7),
            Argument(0), With(CilOperation.LoadFunction, Take), new(0, 1, CilOperation.CallIndirect, new CilOperand.CallSite(new(Kind, [Kind]))),
            With(CilOperation.StoreStaticField, StaticKind));
        Assert.Equal("an instruction of unknown effect", Flow(body).Cause(NodeOf(StaticKind)));
    }

    // Such a load needs no node, so no number of locals changes what it reads.
    [Fact]
    public void ALoadAfterAStoreInItsBlockReadsThatStoreInALocalOfAnyNumber()
    {
        const int last = 500;
        var code = Body(ValueFlowFixtures.Main, [.. Enumerable.Repeat(Kind, last + 1)],
            Number(3), At(CilOperation.StoreLocal, last), At(CilOperation.LoadLocal, last), With(CilOperation.StoreStaticField, StaticKind),
            Number(4), At(CilOperation.StoreLocal, last), Op(CilOperation.Return));
        Assert.Equal("{3}", Values(Flow(code), StaticKind));
    }

    // The two blocks and their edge allow 3 times the allowance, and each local read in the second block costs 2.
    [Theory]
    [InlineData(0, "{4}")]
    [InlineData(1, "{0, 3-4}")]
    public void PastTheAllowanceALocalHoldsEveryValueStoredInIt(int past, string expected)
    {
        var code = ReadsLocalsInItsSecondBlock(past);

        Assert.Equal(expected, Values(Flow(code), StaticKind));
        var closer = Summarizers(allowance: TrackedVariables.CloserAllowance).Create(Types(), Lookups.NoEntries<string, ManagedMethodBody>(), new Sites([]), NoClasses, false);
        Assert.Equal("{4}", Values(Flow(code, closer), StaticKind));
    }

    private static ManagedMethodBody ReadsLocalsInItsSecondBlock(int past)
    {
        var others = 3 * TrackedVariables.Allowance / 2 - 1 + past;
        return Body(ValueFlowFixtures.Main, [.. Enumerable.Repeat(Kind, others + 1)],
        [
            Number(3), At(CilOperation.StoreLocal, others), Number(4), At(CilOperation.StoreLocal, others), To(CilOperation.Branch, 5),
            .. Enumerable.Range(0, others).SelectMany(static local => new[] { At(CilOperation.LoadLocal, local), Op(CilOperation.Pop) }),
            At(CilOperation.LoadLocal, others), With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return),
        ]);
    }

    // Calls: a direct one's arguments go to the callee, a dispatched one's to the site, and a function's address lets
    // anything call it.
    [Fact]
    public void ACallPassesItsArgumentsAndTakesItsResult()
    {
        var direct = Code(Argument(6), Number(3), With(CilOperation.CallVirtual, Read), With(CilOperation.StoreStaticField, StaticKind));
        var flow = Flow(direct, given: (new(ValueNodeKind.Return, Read.CanonicalName), ValueSet.Of(8)));
        Assert.Equal("{3}", flow.Values(new ValueNodeKey(ValueNodeKind.Parameter, Read.CanonicalName, 1)).ToString());
        Assert.Equal("{8}", Values(flow, StaticKind));

        var site = $"{Any.CanonicalName}@2";
        var dispatched = Flow(direct, Summarizer(false, site), (new(ValueNodeKind.Result, site), ValueSet.Of(6)));
        Assert.Equal("{3}", dispatched.Values(new ValueNodeKey(ValueNodeKind.Argument, site, 0)).ToString());
        Assert.Equal("{6}", Values(dispatched, StaticKind));
        Assert.Equal([new(ValueCallKind.Dispatch, site, Read)], Calls(Summarizer(false, site), direct));

        Assert.Equal([new(ValueCallKind.Escape, "", Take)], Calls(Summarizer(), Code(With(CilOperation.LoadFunction, Take), Op(CilOperation.Pop))));
        Assert.Empty(Calls(Summarizer(), Code(Argument(5), Number(1), With(CilOperation.CallVirtual, Invoke), Op(CilOperation.Pop))));
        // A void call leaves nothing on the stack.
        Assert.Equal("{5}", Stored(Number(5), At(CilOperation.StoreLocal, 0), Argument(6), With(CilOperation.Call, MakeLeaf), At(CilOperation.LoadLocal, 0)));

        static ImmutableArray<ValueCall> Calls(IValueFlowSummarizer summarizer, ManagedMethodBody body) =>
            [.. summarizer.Summarize(body).Blocks[0].Parts.SelectMany(static part => part.Calls)];
    }

    [Fact]
    public void ABlockListsWhatItUses()
    {
        var block = Summarizer().Summarize(Code(Number(1), With(CilOperation.NewObject, Make), Op(CilOperation.Pop),
            With(CilOperation.NewObject, MakePair), Op(CilOperation.Pop),
            Argument(6), Number(1), With(CilOperation.StoreField, KindField), Argument(6), Number(1), With(CilOperation.StoreField, NumberField),
            With(CilOperation.LoadStaticField, StaticKind), Op(CilOperation.Pop))).Blocks[0];
        var part = Assert.Single(block.Parts);
        Assert.Equal([Node], part.Constructed);
        Assert.Equal([Node], part.StaticTypes);
        Assert.Equal([NodeOf(KindField), NodeOf(StaticKind)], part.Fields.Select(static field => field.Node));
        Assert.Equal([new(ValueCallKind.Direct, "", Make), new(ValueCallKind.Direct, "", MakePair)], part.Calls);
        Assert.Null(part.Ending);
        Assert.Null(block.Branch);
    }

    // The code after a call, and what a block leaves, wait for the call to end. What a block starts with does not: a call in the
    // method's first block gets the arguments the method started with.
    [Fact]
    public void ACallEndsThePartOfItsBlock()
    {
        var parts = Summarizer().Summarize(Body(Take, [], At(CilOperation.LoadArgument, 0), With(CilOperation.Call, Take),
            With(CilOperation.StoreStaticField, StaticKind), Argument(0), Op(CilOperation.Return))).Blocks[0].Parts;
        Assert.Equal([new(1, new(ValueSource.Of(ValueNodeKey.End(Take)), ValueSet.Of(1)), LeavesValue: true), null],
            parts.Select(static part => part.Ending));
        Assert.Equal([ValueNodeKey.Parameter(Take, 0), new(ValueNodeKind.BlockVariable, Take.CanonicalName, 0, ~0)],
            parts[0].Edges.Select(static edge => edge.Target));
        Assert.Equal([NodeOf(StaticKind), ValueNodeKey.Return(Take), ValueNodeKey.End(Take)],
            parts[1].Edges.Select(static edge => edge.Target).OrderBy(static target => target.Kind == ValueNodeKind.End)
                .ThenBy(static target => target.Kind == ValueNodeKind.Return));
    }

    [Fact]
    public void AMethodReturnsWhatItsBodyDoesUnlessARuntimeTaskIs()
    {
        var plain = Body(Take, [], Number(4), Op(CilOperation.Return));
        Assert.Equal("{4}", Flow(plain).Values(new ValueNodeKey(ValueNodeKind.Return, Take.CanonicalName)).ToString());
        var definition = Take.Definition with { IsRuntimeAsync = true };
        var asynchronous = Body(Take with { Definition = definition }, [], Number(4), Op(CilOperation.Return));
        Assert.True(Flow(asynchronous).Values(new ValueNodeKey(ValueNodeKind.Return, asynchronous.Method.CanonicalName)).IsEmpty);
    }

    // A block nothing reaches has no stack to start with, and adds nothing.
    [Fact]
    public void ABlockNothingReachesAddsNothing()
    {
        var body = Code(To(CilOperation.Branch, 3), Number(5), With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Nop));
        Assert.Equal("{}", Values(Flow(body), StaticKind));
    }

    private static readonly CliTypeIdentity[] Locals = [Kind, KindAddress, Small];

    private static CilInstruction Argument(int index) => At(CilOperation.LoadArgument, index);

    private static CilInstruction Byte() => new(0, 1, CilOperation.ConvertNumeric, new CilOperand.NumericConversion(8, true, false, false, false));

    private static ManagedMethodBody Code(params CilInstruction[] code) => Body(Any, Locals, [.. code, Op(CilOperation.Return)]);

    private static ValueNodeKey Parameter(int index) => new(ValueNodeKind.Parameter, Any.CanonicalName, index);

    // The callers pass 2 and 9.
    private static (ValueNodeKey, ValueSet)[] Arguments(ManagedMethodBody body) =>
        [(new(ValueNodeKind.Parameter, body.Method.CanonicalName, 0), ValueSet.Of(2).Union(ValueSet.Of(9)))];

    private static string Stored(params CilInstruction[] value) => Stored(StaticKind, value);

    private static string Stored(FieldInstanceModel field, params CilInstruction[] value)
    {
        var body = Code([.. value, With(CilOperation.StoreStaticField, field)]);
        return Values(Flow(body, given: Arguments(body)), field);
    }

    private static string Values(ValueFlowGraph flow, FieldInstanceModel field) => flow.Values(NodeOf(field)).ToString();
}
