// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class FieldLoadStepTests
{
    private static readonly EntityKey s_class = KindField.Definition.DeclaringType;
    private readonly ValueWalk _walk = Walk();

    [Fact]
    public void ALoadFromAnUnmadeClassWaitsForItsFirstObject()
    {
        _walk.Enter(0);
        _walk.Push(ValueSource.Object);

        Assert.True(Step(s_class).Apply(Load(CilOperation.LoadField, KindField), _walk));

        Assert.Equal(NodeOf(KindField), _walk.Top.Source.Node);
        Assert.Equal(1, _walk.Height);
        Assert.Equal(new ValueEnding(3, ValueGate.Made(s_class), LeavesValue: true) { Unmade = s_class }, _walk.Parts.Parts[0].Ending);
    }

    // Objects of a class that is not followed may exist already, and a static field needs none.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AnyOtherLoadAlwaysEnds(bool isStatic, bool followed)
    {
        _walk.Enter(0);
        if (!isStatic) _walk.Push(ValueSource.Object);

        Assert.True((followed ? Step(s_class) : Step()).Apply(isStatic
            ? Load(CilOperation.LoadStaticField, StaticKind)
            : Load(CilOperation.LoadField, KindField), _walk));

        Assert.Equal(NodeOf(isStatic ? StaticKind : KindField), _walk.Top.Source.Node);
        Assert.Equal(1, _walk.Height);
        Assert.Null(Assert.Single(_walk.Parts.Parts).Ending);
    }

    private static FieldLoadStep Step(params EntityKey[] constructed) =>
        new(new FieldReader(), new FieldUseRecorder(Types()), Lookups.Of(new HashSet<EntityKey>(constructed)));

    private static CilInstruction Load(CilOperation operation, FieldInstanceModel field) =>
        With(operation, field) with { Offset = 3, NextOffset = 4 };

    private static ValueWalk Walk()
    {
        var body = Body(Main, [], Op(CilOperation.Return));
        return new(body, new TrackedVariablesFactory(Types(), new ArgumentTypeReader(), TrackedVariables.Allowance).Create(body));
    }
}
