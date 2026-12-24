// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshFieldWriterTests
{
    private static readonly CilInstruction Store = new(5, 6, CilOperation.StoreField, new CilOperand.FieldInstance(First));

    private static FreshFieldWriter Writer(IFreshFieldValueReader? values = null, params CliTypeIdentity[] refused) =>
        new(new InstanceFieldReader(), new FakeFieldClassifier(refused), values ?? new FakeFieldValues(), new FreshObjectDropper());

    private static string Write(FreshObjectState state, IFreshFieldValueReader? values = null, params CliTypeIdentity[] refused) =>
        Writer(values, refused).Write(Method(), state, Store).Text();

    [Fact]
    public void AStoreReplacesWhatTheFieldHolds()
    {
        Assert.Equal("9 o1{1:4,2:5} o2{1:0}", Write(State(Number(9), Object(1), Number(4))
            .With(1, (FirstKey, Zero), (SecondKey, Number(5))).With(2, (FirstKey, Zero))));
        Assert.Equal("o1{1:?}", Write(State(Object(1), null).With(1, (FirstKey, Zero))));
    }

    // Nothing else can hold a followed object, so a store elsewhere leaves its fields, but may make the object stored
    // reachable.
    [Fact]
    public void AStoreElsewhereTakesTheValue()
    {
        Assert.Equal("o1{1:0}", Write(State(Local(0), Zero).With(1, (FirstKey, Zero))));
        Assert.Equal("o1{1:0}", Write(State(null, Object(2)).In(2, (false, 0)).With(1, (FirstKey, Zero)).With(2)));
    }

    [Fact]
    public void AnObjectStoredInAnotherIsKnownThroughIt()
    {
        Assert.Equal("l0=o2 o1{1:o2} o2{}", Write(State(Object(1), Object(2)).In(2, (false, 0)).With(1).With(2)));
        Assert.Equal("o1{1:o1}", Write(State(Object(1), Object(1)).With(1)));
        // A field that does not keep it.
        Assert.Equal("o1{1:?}", Write(State(Object(1), Object(2)).With(1).With(2), new FakeFieldValues(Object(2))));
        Assert.Equal("", Write(State(Object(1), Object(1)).With(1), new FakeFieldValues(Object(1))));
    }

    // It may write another field.
    [Fact]
    public void AStoreToAFieldThatMayOverlapTakesTheObject() =>
        Assert.Equal("o3{}", Write(State(Object(1), Object(2)).With(1, (SecondKey, Zero)).With(2).With(3), null, Int32));

    [Fact]
    public void AnObjectWithMoreFieldsThanAreFollowedGoes()
    {
        var fields = Enumerable.Range(10, FreshFieldWriter.MaximumFields - 1)
            .Select(static token => (Field(token, "Field", Int32).Definition.Key, (FreshValue?)Zero)).ToArray();

        Assert.Equal(FreshFieldWriter.MaximumFields,
            Writer().Write(Method(), State(Object(1), Zero).With(1, fields), Store).Objects[1].Count);
        Assert.Empty(Writer().Write(Method(), State(Object(1), Zero).With(1, [.. fields, (SecondKey, Zero)]), Store).Objects);
        Assert.Equal(Number(4), Writer().Write(Method(), State(Object(1), Number(4)).With(1, [.. fields, (FirstKey, Zero)]), Store)
            .Objects[1][FirstKey]);
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var (fields, followed, values, dropper) = (new InstanceFieldReader(), new FakeFieldClassifier(), new FakeFieldValues(), new FreshObjectDropper());
        Assert.Throws<ArgumentNullException>(() => new FreshFieldWriter(null!, followed, values, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldWriter(fields, null!, values, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldWriter(fields, followed, null!, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldWriter(fields, followed, values, null!));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!, State(), Store));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(Method(), null!, Store));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(Method(), State(), null!));
    }
}
