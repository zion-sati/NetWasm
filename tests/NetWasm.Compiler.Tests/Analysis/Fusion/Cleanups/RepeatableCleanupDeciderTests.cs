// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class RepeatableCleanupDeciderTests
{
    private static readonly FieldInstanceModel Third = Field(3, "Third", Int32);
    private readonly Parts _parts = new();

    private RepeatableCleanupDecider Decider(CilMethodBody? body = null) => new(
        body is null ? new NamedBodies() : new NamedBodies((Dispose, body)), new InstanceFieldReader(), _parts, _parts);

    // Reads the fields given.
    private static CilMethodBody Reading(params FieldInstanceModel[] fields)
    {
        var code = new CilBuilder();
        foreach (var field in fields) code.This().Access(CilOperation.LoadField, field).Op(CilOperation.Pop);
        return Body(code.Return());
    }

    private bool IsRepeatable(params FieldInstanceModel[] fields) => Decider(Reading(fields)).IsRepeatable(Dispose, Pair);

    [Fact]
    public void ACleanupThatDoesNothingFromEachNumberItLeavesIsRepeatable()
    {
        _parts.Exits[First.Definition.Key] = [-2, -1];
        _parts.Idle.AddRange([-1, -2]);

        Assert.True(IsRepeatable(First, First));
        Assert.Equal([new(First.Definition.Key, -2), new(First.Definition.Key, -1)], _parts.Asked);
    }

    [Fact]
    public void OneNumberFromWhichItDoesSomethingIsEnoughToRefuse()
    {
        _parts.Exits[First.Definition.Key] = [-2, 0];
        _parts.Idle.Add(-2);
        Assert.False(IsRepeatable(First));

        _parts.Exits[First.Definition.Key] = [-2, null];
        Assert.False(IsRepeatable(First));
    }

    [Fact]
    public void AnyIntegerFieldItReadsCanBeTheOne()
    {
        _parts.Exits[Third.Definition.Key] = [5];
        _parts.Idle.Add(5);

        Assert.True(IsRepeatable(First, Second, Third));
        Assert.Equal([First.Definition.Key, Third.Definition.Key], _parts.Read);
    }

    [Fact]
    public void ACleanupThatReadsNoIntegerFieldIsNotRepeatable()
    {
        Assert.False(IsRepeatable());
        Assert.False(IsRepeatable(Second));
        Assert.False(Decider().IsRepeatable(Dispose, Pair));
        Assert.Empty(_parts.Read);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (bodies, fields) = (new NamedBodies(), new InstanceFieldReader());
        Assert.Throws<ArgumentNullException>(() => new RepeatableCleanupDecider(null!, fields, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RepeatableCleanupDecider(bodies, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RepeatableCleanupDecider(bodies, fields, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new RepeatableCleanupDecider(bodies, fields, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => Decider().IsRepeatable(null!, Pair));
        Assert.Throws<ArgumentNullException>(() => Decider().IsRepeatable(Dispose, null!));
    }

    private sealed class Parts : ICleanupExitReader, IIdleCleanupDecider
    {
        public Dictionary<EntityKey, HashSet<int?>> Exits { get; } = [];

        public List<int> Idle { get; } = [];

        public List<EntityKey> Read { get; } = [];

        public List<FieldNumber> Asked { get; } = [];

        IReadOnlySet<int?>? ICleanupExitReader.Read(MethodInstanceModel method, CliTypeIdentity type, EntityKey field)
        {
            Read.Add(field);
            return Exits.GetValueOrDefault(field);
        }

        public bool IsIdle(MethodInstanceModel method, CliTypeIdentity type, FieldNumber state)
        {
            Asked.Add(state);
            return Idle.Contains(state.Value);
        }
    }
}
