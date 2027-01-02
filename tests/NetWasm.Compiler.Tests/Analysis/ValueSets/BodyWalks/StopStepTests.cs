// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class StopStepTests
{
    private static readonly EntityKey s_class = Main.Definition.DeclaringType;
    private readonly ValueWalk _walk = Walk();

    [Fact]
    public void AStopForAnUnmadeClassWaitsForItsFirstObject()
    {
        _walk.Enter(0);
        _walk.Push(ValueSource.Object);

        Assert.True(Step(s_class).Apply(Stop(new() { RuledOut = true, Unmade = s_class }), _walk));

        Assert.Equal(0, _walk.Height);
        Assert.Equal(new ValueEnding(3, ValueGate.Made(s_class), LeavesValue: false) { Unmade = s_class }, _walk.Parts.Parts[0].Ending);
    }

    // A stop for another reason, and one whose class is not followed here, are throws like any other.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AnyOtherStopIsLeftToTheNextStep(bool named, bool followed)
    {
        _walk.Enter(0);
        _walk.Push(ValueSource.Object);

        Assert.False((followed ? Step(s_class) : Step()).Apply(Stop(new() { RuledOut = true, Unmade = named ? s_class : null }), _walk));
        Assert.False(Step(s_class).Apply(new(3, 4, CilOperation.Throw, new CilOperand.None()), _walk));

        Assert.Equal(1, _walk.Height);
        Assert.Single(_walk.Parts.Parts);
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("constructed", () => new StopStep(null!));
        Assert.Throws<ArgumentNullException>("instruction", () => Step().Apply(null!, _walk));
        Assert.Throws<ArgumentNullException>("walk", () => Step().Apply(Stop(new()), null!));
    }

    private static StopStep Step(params EntityKey[] constructed) => new(Lookups.Of(new HashSet<EntityKey>(constructed)));

    private static CilInstruction Stop(CilOperand.NeverRuns stop) => new(3, 4, CilOperation.Throw, stop);

    private static ValueWalk Walk()
    {
        var body = Body(Main, [], Op(CilOperation.Return));
        return new(body, new TrackedVariablesFactory(Types(), new ArgumentTypeReader(), TrackedVariables.Allowance).Create(body));
    }
}
