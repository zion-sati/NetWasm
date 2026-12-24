// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ManagedCallEffectApplierTests
{
    // Arguments 0 and 1 may alias origins 4 and 5.
    private static readonly ManagedCall Call = new(ByRefFixtures.Method(2, ByRefFixtures.Void), null,
        ImmutableDictionary<int, ImmutableHashSet<int>>.Empty.Add(0, [4]).Add(1, [5]));

    [Fact]
    public void ACalleesEffectsApplyToTheOriginsOfItsArguments()
    {
        var (result, marks) = Apply(["Callee"], ("Callee", ByRefFixtures.Effects([0], [1], [1])));

        Assert.Equal([5], result);
        ByRefFixtures.AssertEffects(marks.ToEffects(), [4], [5], []);
        Assert.Equal(["Callee"], marks.Callees);
    }

    [Fact]
    public void EveryTargetsEffectsAreJoined()
    {
        var (result, marks) = Apply(["First", "Second"],
            ("First", ByRefFixtures.Effects([0], [], [0])), ("Second", ByRefFixtures.Effects([1], [], [1])));

        Assert.Equal([4, 5], result.Order());
        ByRefFixtures.AssertEffects(marks.ToEffects(), [4, 5], [], []);
        Assert.Equal(["First", "Second"], marks.Callees.Order());
    }

    [Fact]
    public void AnArgumentTheCallDoesNotGiveIsIgnored()
    {
        var (result, marks) = Apply(["Callee"], ("Callee", ByRefFixtures.Effects([7], [7], [7])));

        Assert.Empty(result);
        ByRefFixtures.AssertEffects(marks.ToEffects(), [], [], []);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unread")]
    public void ACallThatIsNotKnownMayWriteAndKeepAll(string? target)
    {
        var (result, marks) = Apply(target switch { null => null, "" => [], _ => [target] });

        Assert.Empty(result);
        ByRefFixtures.AssertEffects(marks.ToEffects(), [4, 5], [4, 5], []);
        Assert.Empty(marks.Callees);
    }

    [Theory]
    [InlineData(RuntimeIntrinsic.UnsafeAdd)]
    [InlineData(RuntimeIntrinsic.UnsafeAs)]
    [InlineData(RuntimeIntrinsic.UnsafeAsRef)]
    [InlineData(RuntimeIntrinsic.UnsafeAsRefManaged)]
    [InlineData(RuntimeIntrinsic.UnsafeAddByteOffset)]
    [InlineData(RuntimeIntrinsic.NonZeroAddress)]
    public void AnAddressIntrinsicsResultAliasesItsArguments(RuntimeIntrinsic intrinsic)
    {
        var (result, marks) = Apply(null, intrinsic);

        Assert.Equal([4, 5], result.Order());
        ByRefFixtures.AssertEffects(marks.ToEffects(), [], [], []);
    }

    [Fact]
    public void AnotherIntrinsicIsACall()
    {
        var (result, marks) = Apply(null, RuntimeIntrinsic.UnsafeSizeOf);

        Assert.Empty(result);
        ByRefFixtures.AssertEffects(marks.ToEffects(), [4, 5], [4, 5], []);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ManagedCallEffectApplier(null!, new Targets(null), new Intrinsics(null)));
        Assert.Throws<ArgumentNullException>(() => new ManagedCallEffectApplier(new Calls(), null!, new Intrinsics(null)));
        Assert.Throws<ArgumentNullException>(() => new ManagedCallEffectApplier(new Calls(), new Targets(null), null!));
    }

    private static (ImmutableHashSet<int> Result, ByRefEffectMarks Marks) Apply(string[]? targets,
        params (string Method, ManagedByRefMethodEffects Effects)[] known) => Apply(targets, null, known);

    private static (ImmutableHashSet<int> Result, ByRefEffectMarks Marks) Apply(string[]? targets, RuntimeIntrinsic? intrinsic,
        params (string Method, ManagedByRefMethodEffects Effects)[] known)
    {
        var marks = new ByRefEffectMarks();
        var request = ByRefFixtures.Request(ByRefFixtures.Empty()) with
        {
            Effects = Lookups.Of(known.ToDictionary(entry => entry.Method, entry => entry.Effects)),
        };
        return (new ManagedCallEffectApplier(new Calls(), new Targets(targets), new Intrinsics(intrinsic))
            .Apply(request, ByRefFixtures.I(0, CilOperation.Call), [], marks), marks);
    }

    private sealed class Calls : IManagedCallReader
    {
        public ManagedCall Read(CilInstruction instruction, IReadOnlyList<ImmutableHashSet<int>> stack) => Call;
    }

    private sealed class Targets(string[]? targets) : IManagedCallTargetFinder
    {
        public IReadOnlyCollection<string>? Find(ByRefBodyRequest request, CilInstruction instruction, ManagedCall call) => targets;
    }

    private sealed class Intrinsics(RuntimeIntrinsic? found) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = found.GetValueOrDefault();
            return found is not null;
        }
    }
}
