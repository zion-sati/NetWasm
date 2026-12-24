// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshFieldStateReaderTests
{
    private static FreshFieldStateReader Reader(params CliTypeIdentity[] refused) =>
        new(new InstanceFieldReader(), new FakeFieldClassifier(refused), new FakeFieldDefaults());

    private static CilInstruction Load(FieldInstanceModel field) => new(5, 6, CilOperation.LoadField, new CilOperand.FieldInstance(field));

    [Fact]
    public void AFieldGivesWhatItHoldsOrItsDefault()
    {
        var state = State(Object(1)).With(1, (FirstKey, Local(2)), (SecondKey, null));

        Assert.Equal(Local(2), Reader().Read(state, Load(First)));
        Assert.Null(Reader().Read(state, Load(Second)));
        Assert.Equal(Null, Reader().Read(state, Load(Link)));
    }

    [Fact]
    public void AFieldThatMayOverlapAndAnObjectNotFollowedGiveNothing()
    {
        Assert.Null(Reader(Int32).Read(State(Object(1)).With(1), Load(First)));
        Assert.Null(Reader().Read(State(Local(1)), Load(First)));
        Assert.Null(Reader().Read(State(), Load(First)));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new FreshFieldStateReader(null!, new FakeFieldClassifier(), new FakeFieldDefaults()));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldStateReader(new InstanceFieldReader(), null!, new FakeFieldDefaults()));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldStateReader(new InstanceFieldReader(), new FakeFieldClassifier(), null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, Load(First)));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(State(), null!));
    }
}
