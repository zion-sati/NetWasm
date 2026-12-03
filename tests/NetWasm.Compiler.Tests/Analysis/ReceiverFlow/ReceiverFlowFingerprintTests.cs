// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A method's receiver-flow fingerprint, over summaries shaped as the summarizer makes them: a dispatched call's site key
// is the caller and the call's offset, a call's result and a local store are keyed by offset. Moving code keeps the
// fingerprint; any change to what flows where, or through which casts, changes it.
public sealed class ReceiverFlowFingerprintTests
{
    private const string Caller = "[Flow]Owner::Run";
    private static readonly AssemblyIdentity Assembly = new("Flow");
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Fixtures", "Shape", false);
    private static readonly CliTypeIdentity Square = Fixture.Square;
    private static readonly CliTypeIdentity Circle = Fixture.Circle;
    private static readonly MethodInstanceModel Area = Method("Area", 2, Shape);
    private static readonly MethodInstanceModel Perimeter = Method("Perimeter", 3, Shape);

    [Fact]
    public void MovingCodeKeepsTheFingerprint()
    {
        Assert.Equal(Of(Summary(offset: 0x10)), Of(Summary(offset: 0x24)));
    }

    // The edges are a set, and a local's stores rank among that local's: the same stores in another order (two
    // statements storing to different locals swapped) keep the fingerprint; the same values into one local's two stores,
    // swapped, do not.
    [Fact]
    public void ReorderingStoresToDifferentLocalsKeepsTheFingerprint()
    {
        ReceiverFlowSummary Stores(int square, int squareLocal, int circle, int circleLocal, bool squareFirst)
        {
            FlowEdge Square() => new(Allocated(Fixture.Square), new(FlowNodeKind.LocalStore, Caller, square, squareLocal), Shape);
            FlowEdge Circle() => new(Allocated(Fixture.Circle), new(FlowNodeKind.LocalStore, Caller, circle, circleLocal), Shape);
            return Summary(0x10) with { Edges = squareFirst ? [Square(), Circle()] : [Circle(), Square()] };
        }

        Assert.Equal(Of(Stores(4, 0, 8, 1, squareFirst: true)), Of(Stores(8, 0, 4, 1, squareFirst: false)));
        Assert.NotEqual(Of(Stores(4, 0, 8, 0, squareFirst: true)), Of(Stores(8, 0, 4, 0, squareFirst: true)));
    }

    public static TheoryData<string> Changes => ["allocated type", "cast", "target", "edge", "site", "reached", "escape"];

    [Theory]
    [MemberData(nameof(Changes))]
    public void ChangingWhatFlowsWhereChangesTheFingerprint(string change)
    {
        var before = Summary(0x10);
        var after = change switch
        {
            "allocated type" => before with { Edges = before.Edges.SetItem(0, before.Edges[0] with { Source = Allocated(Circle) }) },
            "cast" => before with
            {
                Edges = before.Edges.SetItem(1, before.Edges[1] with
                {
                    Source = new FlowSource.Node(new(FlowNodeKind.Result, Caller, 0x10), [Square]),
                }),
            },
            "target" => before with
            {
                Edges = before.Edges.SetItem(1, before.Edges[1] with { Target = new(FlowNodeKind.Field, "[Flow]Owner::Other") }),
            },
            "edge" => before with
            {
                Edges = before.Edges.Add(new(Allocated(Circle), new(FlowNodeKind.Field, "[Flow]Owner::Last"), Shape)),
            },
            "site" => before with { Sites = [before.Sites[0] with { Declaration = Perimeter }] },
            "reached" => before with { Reached = [Perimeter] },
            _ => before with { AddressEscapes = [Area] },
        };

        Assert.NotEqual(Of(before), Of(after));
    }

    // A top whose delegates the analysis all saw made (a node past its object cap) is another source than one standing
    // for delegates made where it does not see: an invoke of the first calls only the delegates it knows.
    [Fact]
    public void AFollowedTopIsAnotherSourceThanAnUnfollowedOne()
    {
        static ReceiverFlowSummary Top(bool followed)
        {
            var summary = Summary(0x10);
            var top = new FlowSource.Top(FlowBound.Of(Shape, "more than 8 types") with { Followed = followed });
            return summary with { Edges = summary.Edges.SetItem(0, summary.Edges[0] with { Source = top }) };
        }

        Assert.NotEqual(Of(Top(followed: false)), Of(Top(followed: true)));
    }

    // Another method's site keeps its key: only the caller's own offsets are renamed.
    [Fact]
    public void AnotherMethodsSiteIsNotRenamed()
    {
        static ReceiverFlowSummary Into(string site) =>
            new([new(Allocated(Square), new(FlowNodeKind.Receiver, site), Shape)], [], [], [], []);

        Assert.NotEqual(Of(Into("[Flow]Owner::Other@00000010")), Of(Into("[Flow]Owner::Other@00000020")));
        Assert.Equal(Of(Into($"{Caller}@00000010")), Of(Into($"{Caller}@00000020")));
    }

    // A square allocated into a field, a dispatched Area call on it at the offset given, and its result stored.
    private static ReceiverFlowSummary Summary(int offset)
    {
        var site = $"{Caller}@{offset:x8}";
        var result = new FlowNodeKey(FlowNodeKind.Result, Caller, offset);
        return new(
            [
                new(Allocated(Square), new(FlowNodeKind.Field, "[Flow]Owner::Value"), Shape),
                new(new FlowSource.Node(result, []), new(FlowNodeKind.Field, "[Flow]Owner::Result"), Shape),
                new(new FlowSource.Node(new(FlowNodeKind.Field, "[Flow]Owner::Value"), []), new(FlowNodeKind.Receiver, site), Shape),
                new(new FlowSource.Node(result, []), new(FlowNodeKind.LocalStore, Caller, offset + 5), Shape),
            ],
            [new(FlowSiteKind.Dispatch, site, Area, 0, result)],
            [Area],
            [],
            []);
    }

    private static FlowSource.Object Allocated(CliTypeIdentity type) => new(new FlowObject.Exact(type));

    private static Metadata.Inputs.InputFingerprint Of(ReceiverFlowSummary summary) => ReceiverFlowFingerprint.Of(Caller, summary);

    private static MethodInstanceModel Method(string name, int token, CliTypeIdentity declaring)
    {
        var signature = new MethodSignatureModel(Shape, []);
        return new(new(new(Assembly, token), new(Assembly, 0x02000001), name, false, signature, 1), declaring, [], signature);
    }

    private static class Fixture
    {
        public static readonly CliTypeIdentity Square = CliTypeIdentity.Named(Assembly, "Fixtures", "Square", false);
        public static readonly CliTypeIdentity Circle = CliTypeIdentity.Named(Assembly, "Fixtures", "Circle", false);
    }
}
