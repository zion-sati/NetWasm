// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// Which groups the body reaches and what parent each names, over fakes of the searches.
public sealed class StructuredExceptionReachabilityValidatorTests
{
    private readonly Roots _roots = new();
    private readonly References _references = new();
    private readonly Parents _parents = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionReachabilityValidator(null!, _references, _parents));
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionReachabilityValidator(_roots, null!, _parents));
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionReachabilityValidator(_roots, _references, null!));
        Assert.Throws<ArgumentNullException>(() => Validator().Validate(null!));
    }

    [Fact]
    public void ABodyWithNoGroupsAndAMethodWithNoGroupsIsAccepted() => Validator().Validate(Method());

    [Fact]
    public void EveryGroupTheBodyReachesThroughItsReferencesIsAccepted()
    {
        var method = Groups(0, 1, 2);
        _roots.Answers[method.Body] = [new(0)];
        _references.Answers[new(0)] = [new(new(1), new(0))];
        _references.Answers[new(1)] = [new(new(2), new(1))];

        Validator().Validate(method);

        Assert.Equal([new StructuredExceptionGroupId(0), new(1), new(2)], _references.Asked);
    }

    [Fact]
    public void AReferenceChainIsWalkedWithoutRecursion()
    {
        const int Depth = 50000;
        var method = Method();
        var groups = Enumerable.Range(0, Depth).Select(id => Group(method, id)).ToArray();
        method = With(method, groups);
        _roots.Answers[method.Body] = [new(0)];
        for (var id = 0; id < Depth - 1; id++) _references.Answers[new(id)] = [new(new(id + 1), new(id))];

        Validator().Validate(method);

        Assert.Equal(Depth, _references.Asked.Count);
    }

    [Fact]
    public void AGroupNoRootReachesIsRejected()
    {
        var method = Groups(0, 1);
        _roots.Answers[method.Body] = [new(0)];

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(method));

        Assert.Contains("unreachable exception group", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AReferenceToAGroupTheMethodDoesNotHaveIsRejected()
    {
        var method = Groups(0);
        _roots.Answers[method.Body] = [new(0)];
        _references.Answers[new(0)] = [new(new(9), new(0))];

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(method));

        Assert.Contains("unknown exception group", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARootThatTheMethodDoesNotHaveIsRejected()
    {
        var method = Groups(0);
        _roots.Answers[method.Body] = [new(9)];

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(method));

        Assert.Contains("unknown exception group", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGroupThatNamesAParentTheMatcherRefusesIsRejected()
    {
        var method = Groups(0, 1);
        _roots.Answers[method.Body] = [new(0)];
        _references.Answers[new(0)] = [new(new(1), new(0))];
        _parents.Refused = new(0);

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(method));

        Assert.Contains("inconsistent parent", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EachGroupIsMatchedAgainstTheParentItsReferenceExpects()
    {
        var method = With(Method(), Group(Method(), id: 0), Group(Method(), id: 1, parent: new(0)));
        _roots.Answers[method.Body] = [new(0)];
        _references.Answers[new(0)] = [new(new(1), new(0))];

        Validator().Validate(method);

        Assert.Equal([(null, null), (new StructuredExceptionGroupId(0), new StructuredExceptionGroupId(0))],
            _parents.Asked);
    }

    [Fact]
    public void AGroupReachedFromTwoPlacesIsWalkedOnce()
    {
        var method = Groups(0, 1);
        _roots.Answers[method.Body] = [new(0), new(1)];
        _references.Answers[new(0)] = [new(new(1), new(0))];

        Validator().Validate(method);

        Assert.Equal([new StructuredExceptionGroupId(0), new(1)], _references.Asked);
    }

    [Fact]
    public void ARootListedTwiceIsWalkedOnce()
    {
        var method = Groups(0);
        _roots.Answers[method.Body] = [new(0), new(0)];

        Validator().Validate(method);

        Assert.Equal([new StructuredExceptionGroupId(0)], _references.Asked);
    }

    private StructuredExceptionReachabilityValidator Validator() => new(_roots, _references, _parents);

    private static StructuredMethod Groups(params int[] ids)
    {
        var method = Method();
        return With(method, [.. ids.Select(id => Group(method, id))]);
    }

    private sealed class Roots : IStructuredRootGroupFinder
    {
        public Dictionary<StructuredSequence, StructuredExceptionGroupId[]> Answers { get; } = new(ReferenceEqualityComparer.Instance);

        public IReadOnlyList<StructuredExceptionGroupId> Find(StructuredSequence sequence) =>
            Answers.TryGetValue(sequence, out var answer) ? answer : [];
    }

    private sealed class References : IStructuredExceptionReferenceFinder
    {
        public Dictionary<StructuredExceptionGroupId, StructuredExceptionReference[]> Answers { get; } = [];

        public List<StructuredExceptionGroupId> Asked { get; } = [];

        public IEnumerable<StructuredExceptionReference> Find(StructuredExceptionGroup group)
        {
            Asked.Add(group.Id);
            return Answers.TryGetValue(group.Id, out var answer) ? answer : [];
        }
    }

    private sealed class Parents : IStructuredExceptionParentMatcher
    {
        public StructuredExceptionGroupId? Refused { get; set; }

        public List<(StructuredExceptionGroupId?, StructuredExceptionGroupId?)> Asked { get; } = [];

        public bool Matches(StructuredExceptionGroupId? parent, StructuredExceptionGroupId? expected, StructuredMethod method)
        {
            Asked.Add((parent, expected));
            return Refused is null || expected != Refused;
        }
    }
}
