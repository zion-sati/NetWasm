// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class OwnTypeTriggerDeciderTests
{
    private readonly Program _program = new();

    [Fact]
    public void AStaticMethodOrConstructorTriggersItsPreciseType()
    {
        Assert.True(Triggers("Run", isStatic: true, B, B));
        Assert.True(Triggers(".ctor", isStatic: false, B, B));
        Assert.False(Triggers("Run", isStatic: false, B, B));
        Assert.False(Triggers("Run", isStatic: true, A, B));
        Assert.False(Triggers("Run", isStatic: true, A, A));
        Assert.False(Triggers("Run", isStatic: true, Plain, Plain));
    }

    [Fact]
    public void AnInstantiationTriggersOnlyItself()
    {
        var definition = CliTypeIdentity.Named(Assembly, "", "Box`1", false);
        StaticFieldOwner Of(CliTypeIdentity argument) => new(B.Type, CliTypeIdentity.GenericInstantiation(definition, [argument]));
        var ints = Of(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
        var longs = Of(CliTypeIdentity.Primitive("i8", CliValueKind.I8));

        Assert.True(Triggers("Run", isStatic: true, ints, ints));
        Assert.False(Triggers("Run", isStatic: true, ints, longs));
    }

    [Fact]
    public void ABodyAndAnOwnerAreRequired()
    {
        var decider = new OwnTypeTriggerDecider(_program);

        Assert.Throws<ArgumentNullException>("body", () => decider.Triggers(null!, A));
        Assert.Throws<ArgumentNullException>("owner", () => decider.Triggers(Body(), null!));
    }

    private bool Triggers(string name, bool isStatic, StaticFieldOwner declaring, StaticFieldOwner owner)
    {
        var body = Body();
        var method = body.Method with { Name = name, IsStatic = isStatic, DeclaringType = declaring.Type };
        return new OwnTypeTriggerDecider(_program).Triggers(body with
        {
            Method = method,
            MethodInstance = declaring.Instantiation is { } type ? new(method, type, [], method.Signature) : null,
        }, owner);
    }
}
