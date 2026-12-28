// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class CalledArgumentTypeSelectorTests
{
    private static readonly MethodInstanceModel Callee = Method("Callee", 10, 3, returns: false);

    // The first of three arguments lies under the other two at the call.
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void TheClassOfAnObjectTheCalleeCallsIsSelected(int argument, int depth)
    {
        var facts = new Facts(new TypeFact(Square, IsExact: true));

        Assert.Equal(Square, new CalledArgumentTypeSelector(new Finds(Shape), facts).Select(new(static () => null!), 7, Callee, argument));
        Assert.Equal((7, depth), (facts.Consumer, facts.Depth));
    }

    [Fact]
    public void AnyOtherValueIsNot()
    {
        Assert.Null(Select(new TypeFact(Square, IsExact: false)));
        Assert.Null(Select(null));
        // Its methods take an address.
        Assert.Null(Select(new TypeFact(Point, IsExact: true)));

        static CliTypeIdentity? Select(TypeFact? fact) =>
            new CalledArgumentTypeSelector(new Finds(Shape), new Facts(fact)).Select(new(static () => null!), 7, Callee, 1);
    }

    [Fact]
    public void ACalleeThatCallsNothingOnItLeavesTheCallersTypesUnread() => Assert.Null(
        new CalledArgumentTypeSelector(new Finds(), new Facts(new TypeFact(Square, IsExact: true)))
            .Select(new(static () => throw new InvalidOperationException()), 7, Callee, 1));

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var facts = new Facts(null);
        var selector = new CalledArgumentTypeSelector(new Finds(), facts);

        Assert.Throws<ArgumentNullException>(() => new CalledArgumentTypeSelector(null!, facts));
        Assert.Throws<ArgumentNullException>(() => new CalledArgumentTypeSelector(new Finds(), null!));
        Assert.Throws<ArgumentNullException>(() => selector.Select(null!, 7, Callee, 1));
        Assert.Throws<ArgumentNullException>(() => selector.Select(new(static () => null!), 7, null!, 1));
    }

    [Fact]
    public void ACompileWithoutThemSelectsNone() =>
        Assert.Null(UnselectedArgumentTypes.Instance.Select(new(static () => null!), 7, Callee, 1));

    private sealed class Finds(params CliTypeIdentity[] called) : IArgumentTypeTestFinder
    {
        public ImmutableArray<CliTypeIdentity> Find(MethodInstanceModel callee, int argument) => [.. called];
    }

    private sealed class Facts(TypeFact? fact) : IReferenceTypeFactReader
    {
        internal int Consumer { get; private set; }

        internal int Depth { get; private set; }

        public TypeFact? Read(TypeFactBody body, int consumer) => throw new NotSupportedException();

        public TypeFact? Read(TypeFactBody body, int consumer, int depth)
        {
            (Consumer, Depth) = (consumer, depth);
            return fact;
        }
    }
}
