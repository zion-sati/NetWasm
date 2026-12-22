// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// What a group's code refers to, and the parent each reference must name, over a fake of the root group search.
public sealed class StructuredExceptionReferenceFinderTests
{
    private readonly Roots _roots = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionReferenceFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionReferenceFinder(_roots).Find(null!));
    }

    [Fact]
    public void AGroupWhoseCodeReferencesNothingHasNoReference()
    {
        var method = Method();

        Assert.Empty(Finder().Find(Group(method)));
    }

    [Fact]
    public void ANestedGroupAndTheGroupsInTheProtectedCodeArePartOfTheGroup()
    {
        var method = Method();
        var code = Regions(1);
        _roots.Answers[code] = [new(5)];
        var group = Group(method, id: 4) with
        {
            ProtectedParts = [new StructuredNestedExceptionGroup(new(8)), new StructuredExceptionCode(code)],
        };

        Assert.Equal(
            [new StructuredExceptionReference(new(8), new(4)), new(new(5), new(4))],
            Finder().Find(group));
    }

    [Fact]
    public void TheGroupsInEachHandlerAndFilterArePartOfTheGroup()
    {
        var method = Method();
        var handler = Regions(1);
        var filter = Regions(2);
        var finallyHandler = Regions(3);
        _roots.Answers[handler] = [new(5)];
        _roots.Answers[filter] = [new(6)];
        _roots.Answers[finallyHandler] = [new(7)];
        var group = Group(method, id: 4) with
        {
            Clauses = [Filter(method) with { HandlerBody = handler, FilterBody = filter }, Finally(method) with { HandlerBody = finallyHandler }],
        };

        Assert.Equal(
            [new StructuredExceptionReference(new(5), new(4)), new(new(6), new(4)), new(new(7), new(4))],
            Finder().Find(group));
    }

    // The code after the group runs in the group's parent.
    [Fact]
    public void TheGroupsInTheContinuationsAndTheDispatcherExitsArePartOfTheGroupsParent()
    {
        var method = Method();
        var continuation = Regions(1);
        var exit = Regions(2);
        _roots.Answers[continuation] = [new(5)];
        _roots.Answers[exit] = [new(6)];
        var block = Block(method).Id;
        var group = Group(method, id: 4, parent: new(2)) with
        {
            NormalContinuations = [new(new(0), 0, block, continuation)],
            ContinuationDispatcher = new(block, [], [new(block, exit)]),
        };

        Assert.Equal(
            [new StructuredExceptionReference(new(5), new(2)), new(new(6), new(2))],
            Finder().Find(group));
    }

    [Fact]
    public void AGroupWithNoParentPassesNoParentToTheCodeAfterIt()
    {
        var method = Method();
        var continuation = Regions(1);
        _roots.Answers[continuation] = [new(5)];
        var group = Group(method, id: 4) with { NormalContinuations = [new(new(0), 0, Block(method).Id, continuation)] };

        Assert.Equal([new StructuredExceptionReference(new(5), null)], Finder().Find(group));
    }

    private StructuredExceptionReferenceFinder Finder() => new(_roots);

    private sealed class Roots : IStructuredRootGroupFinder
    {
        public Dictionary<StructuredSequence, StructuredExceptionGroupId[]> Answers { get; } = new(ReferenceEqualityComparer.Instance);

        public IReadOnlyList<StructuredExceptionGroupId> Find(StructuredSequence sequence) =>
            Answers.TryGetValue(sequence, out var answer) ? answer : [];
    }
}
