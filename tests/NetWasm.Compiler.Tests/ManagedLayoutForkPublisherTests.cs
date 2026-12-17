// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

public sealed class ManagedLayoutForkPublisherTests
{
    [Fact]
    public void PublishesEquivalentAdditionsAndSynchronizesLaterBatch()
    {
        var original = Baseline();
        var first = new ManagedValueLayoutState(original);
        var second = new ManagedValueLayoutState(original);
        var newType = Type("new");
        first.Values.Add(newType, Layout(newType, 8));
        second.Values.Add(newType, Layout(newType, 8));
        first.CompletedMetadataLayouts.Add(newType);
        second.CompletedMetadataLayouts.Add(newType);
        var publisher = new ManagedLayoutForkPublisher(original, [first, second]);

        publisher.Publish();

        Assert.Equal(8, original.Values[newType].Size);
        Assert.Contains(newType, first.CompletedMetadataLayouts);
        Assert.Contains(newType, second.CompletedMetadataLayouts);
        var laterType = Type("later");
        second.Values.Add(laterType, Layout(laterType, 12));
        second.ConstructedFields.Add("later-field", new FieldLayout(4));
        publisher.Publish();
        Assert.Equal(12, original.Values[laterType].Size);
        Assert.Equal(12, first.Values[laterType].Size);
        Assert.Equal(new FieldLayout(4), first.ConstructedFields["later-field"]);
    }

    [Fact]
    public void RejectsConflictingAdditionsWithoutPublication()
    {
        var newType = Type("new");
        var original = Baseline();
        var first = new ManagedValueLayoutState(original);
        var second = new ManagedValueLayoutState(original);
        first.Values.Add(newType, Layout(newType, 8));
        first.ConstructedFields.Add("field", new FieldLayout(4));
        second.Values.Add(newType, Layout(newType, 12));
        var publisher = new ManagedLayoutForkPublisher(original, [first, second]);

        Assert.Throws<InvalidOperationException>(publisher.Publish);
        Assert.DoesNotContain(newType, original.Values.Keys);
        Assert.Empty(original.ConstructedFields);
        Assert.DoesNotContain("field", second.ConstructedFields.Keys);
    }

    [Fact]
    public void RejectsACompletedLayoutWithoutItsValueLayoutWithoutPublication()
    {
        var newType = Type("new");
        var original = Baseline();
        var worker = new ManagedValueLayoutState(original);
        worker.Values.Add(newType, Layout(newType, 8));
        worker.CompletedMetadataLayouts.Add(Type("missing"));
        var publisher = new ManagedLayoutForkPublisher(original, [worker]);

        Assert.Throws<InvalidOperationException>(publisher.Publish);
        Assert.DoesNotContain(newType, original.Values.Keys);
    }

    // The original's own completed layouts are checked at the first publication too.
    [Fact]
    public void RejectsAnOriginalCompletedLayoutWithoutItsValueLayout()
    {
        var original = Baseline();
        original.CompletedMetadataLayouts.Add(Type("missing"));
        var publisher = new ManagedLayoutForkPublisher(original, [new ManagedValueLayoutState(original)]);

        Assert.Throws<InvalidOperationException>(publisher.Publish);
    }

    // A fork can neither drop nor change a layout: adding one it holds again fails where it is added.
    [Fact]
    public void AForkCannotResolveALayoutItHoldsAgain()
    {
        var original = Baseline();
        var baselineType = Type("base");
        var worker = new ManagedValueLayoutState(original);

        Assert.Throws<ArgumentException>(() => worker.Values.Add(baselineType, Layout(baselineType, 12)));
        Assert.False(worker.Values.TryAdd(baselineType, Layout(baselineType, 12)));
        Assert.False(worker.CompletedMetadataLayouts.Add(baselineType));
        Assert.Equal(4, worker.Values[baselineType].Size);
    }

    // A fork must start as the original: one that lacks or reorders the original's layouts is rejected when made.
    [Fact]
    public void RejectsAForkThatDoesNotStartAsTheOriginal()
    {
        var original = Baseline();
        var other = new ManagedValueLayoutState();
        var type = Type("other");
        other.Values.Add(type, Layout(type, 4));

        Assert.Throws<InvalidOperationException>(() => new ManagedLayoutForkPublisher(original, [new ManagedValueLayoutState()]));
        Assert.Throws<InvalidOperationException>(() => new ManagedLayoutForkPublisher(original, [other]));
    }

    // A later publication reads what was added since the last one: what a worker took from another's publication is
    // not its own addition, and equivalent additions of one key publish once, in worker order.
    [Fact]
    public void ALaterPublicationPublishesOnlyWhatWasAddedSince()
    {
        var original = Baseline();
        var first = new ManagedValueLayoutState(original);
        var second = new ManagedValueLayoutState(original);
        var one = Type("one");
        var two = Type("two");
        var three = Type("three");
        first.Values.Add(one, Layout(one, 8));
        second.Values.Add(two, Layout(two, 12));
        var publisher = new ManagedLayoutForkPublisher(original, [first, second]);
        publisher.Publish();

        first.Values.Add(three, Layout(three, 16));
        second.Values.Add(three, Layout(three, 16));
        publisher.Publish();

        Assert.Equal([Type("base"), one, two, three], original.Values.Keys);
        Assert.Equal([Type("base"), one, two, three], first.Values.Keys);
        Assert.Equal([Type("base"), two, one, three], second.Values.Keys);
        Assert.Equal(original.Values.Count, original.Values.Added.Count);
    }

    [Fact]
    public void RejectsConcurrentMutationOfOriginalBeforePublishing()
    {
        var original = Baseline();
        var worker = new ManagedValueLayoutState(original);
        var publisher = new ManagedLayoutForkPublisher(original, [worker]);
        var extra = Type("other");
        original.Values.Add(extra, Layout(extra, 8));

        Assert.Throws<InvalidOperationException>(publisher.Publish);
        Assert.DoesNotContain(extra, worker.Values.Keys);
    }

    private static ManagedValueLayoutState Baseline()
    {
        var state = new ManagedValueLayoutState();
        var type = Type("base");
        state.Values.Add(type, Layout(type, 4));
        state.CompletedMetadataLayouts.Add(type);
        return state;
    }

    private static CliTypeIdentity Type(string name) =>
        CliTypeIdentity.Primitive(name, CliValueKind.I4);

    private static ValueLayout Layout(CliTypeIdentity type, int size) =>
        new(type, size, 4, ImmutableArray<int>.Empty);
}
