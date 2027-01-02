// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class ValueWalkTests
{
    private readonly ValueWalk _walk = Walk();

    [Fact]
    public void AStepKeepsTheValueAndAnUnknownOneMakesAnother()
    {
        var slot = _walk.New(ValueSource.Constant(ValueSet.Of(9))) with { Constant = 9 };
        var less = _walk.After(slot, ValueTransform.Subtract(1));
        Assert.Equal(slot.Identity, less.Identity);
        Assert.Null(less.Constant);
        var unknown = _walk.After(less, ValueTransform.Narrow);
        Assert.NotEqual(slot.Identity, unknown.Identity);
        Assert.Equal("arithmetic", unknown.Source.Cause);
    }

    [Fact]
    public void AnAddressTakenOffTheStackLetsItsFieldHoldAnyValue()
    {
        _walk.Enter(0);
        _walk.Push(_walk.New(ValueSource.Unfollowed) with { Address = NodeOf(KindField) });
        _walk.Push(ValueSource.Object);
        _walk.Take();
        Assert.Empty(_walk.Facts.Edges);
        _walk.Take();
        Assert.Equal(NodeOf(KindField), Assert.Single(_walk.Facts.Edges).Target);
        Assert.Equal(0, _walk.Height);
    }

    [Fact]
    public void AStoreKeepsWhatItsTypeDoes()
    {
        var kept = new KeptValueReader(Types());
        var large = _walk.New(ValueSource.Constant(ValueSet.Of(300))) with { Constant = 300 };
        Assert.Equal(large, kept.Read(_walk, large, Kind));
        Assert.Null(kept.Read(_walk, large, Small).Constant);
        Assert.Equal(30, kept.Read(_walk, large with { Constant = 30 }, Small).Constant);
    }

    // A static field's use may run its class's constructor, even where the analysis does not follow its type.
    [Fact]
    public void AFieldsUseIsRecordedByItsType()
    {
        _walk.Enter(0);
        var uses = new FieldUseRecorder(Types());
        Assert.True(uses.Record(_walk, Named(KindField)));
        Assert.False(uses.Record(_walk, Named(NumberField)));
        Assert.Empty(_walk.Facts.StaticTypes);
        Assert.False(uses.Record(_walk, Named(Field(9, Leaf, "Count", Int, isStatic: true))));
        Assert.Equal([Leaf], _walk.Facts.StaticTypes);
        Assert.Equal([NodeOf(KindField)], _walk.Facts.Fields.Select(static field => field.Node));
    }

    [Fact]
    public void AComparisonTakesTheOperandThatIsNoConstant()
    {
        _walk.Enter(0);
        var reader = new ComparedValueReader(new ValueComparisonReader());
        var (value, three) = (_walk.New(ValueSource.Unfollowed), _walk.New(ValueSource.Unfollowed) with { Constant = 3 });
        Assert.Equal(value, Read(value, three)!.Value.Slot);
        Assert.Equal(value, Read(three, value)!.Value.Slot);
        Assert.Null(Read(value, value));

        ComparedValue? Read(ValueSlot first, ValueSlot second)
        {
            _walk.Push(first);
            _walk.Push(second);
            return reader.Read(_walk, CilOperation.CompareEqual);
        }
    }

    // The instructions a step cannot follow leave the walk as it was, for the step of unknown ones.
    [Fact]
    public void AStepThatCannotFollowChangesNothing()
    {
        _walk.Enter(0);
        _walk.Push(ValueSource.Unfollowed);
        _walk.Push(ValueSource.Unfollowed);
        Assert.False(new OffsetValueStep().Apply(Op(CilOperation.Add), _walk));
        Assert.False(new ConvertedValueStep().Apply(new(0, 1, CilOperation.ConvertNumeric,
            new CilOperand.NumericConversion(64, true, false, false, false)), _walk));
        Assert.False(new TypeTestStep(new CarriedSlotClassifier(false)).Apply(Op(CilOperation.IsInstance), _walk));
        Assert.False(new FunctionAddressStep(new Calls()).Apply(Op(CilOperation.LoadFunction), _walk));
        // Neither the callee nor the field is named.
        var (types, fields) = (Types(), new FieldReader());
        var values = new TypedValueFlow(types, new KeptValueReader(types));
        var (uses, passer) = (new FieldUseRecorder(types), new CallArgumentPasser(values));
        Assert.False(new NewObjectStep(new Calls(), passer).Apply(Op(CilOperation.NewObject), _walk));
        var invokes = new DelegateInvokeClassifier(new DelegateTypes());
        var queries = new LaterAnsweredQueryClassifier(new ProgramFacts());
        Assert.False(new CallStep(new Calls(), passer, new SiteKeys(), Lookups.Of(new HashSet<string>()), new ReceiverReadingCallClassifier(), invokes,
            new CallEndReader(invokes, queries, new NoIntrinsics()), new CallResultReader(types, invokes, queries)).Apply(Op(CilOperation.Call), _walk));
        Assert.False(new FieldLoadStep(fields, uses, NoClasses).Apply(Op(CilOperation.LoadField), _walk));
        Assert.False(new FieldStoreStep(fields, uses, values).Apply(Op(CilOperation.StoreField), _walk));
        Assert.False(new FieldAddressStep(fields, uses).Apply(Op(CilOperation.LoadFieldAddress), _walk));
        Assert.Equal(2, _walk.Height);
        new UnknownValueStep().Apply(Op(CilOperation.Multiply), _walk);
        Assert.Equal("Multiply", _walk.Top.Source.Cause);
        Assert.Equal(1, _walk.Height);
    }

    private static ValueWalk Walk()
    {
        ManagedMethodBody body = Body(Main, [], Op(CilOperation.Return));
        return new(body, new TrackedVariablesFactory(Types(), new ArgumentTypeReader(), TrackedVariables.Allowance).Create(body));
    }
}
