// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class ExactArgumentTypeSelectorTests
{
    private static readonly MethodInstanceModel Callee = Method("Callee", 10, 3, returns: false);

    // The callee's argument 1 of three is one below the top of the stack at the call.
    [Fact]
    public void AClassTheCalleeComparesWithIsSelected()
    {
        var facts = new Facts(new TypeFact(Square, IsExact: true));

        Assert.Equal(Square, Select(facts, Circle, Square));
        Assert.Equal((7, 1), (facts.Consumer, facts.Depth));
    }

    // The first of three arguments lies under the other two.
    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    public void TheArgumentsPlaceOnTheStackIsRead(int argument, int depth)
    {
        var facts = new Facts(new TypeFact(Square, IsExact: true));

        Assert.Equal(Square, new ExactArgumentTypeSelector(new Finds(Square), facts).Select(Types(), 7, Callee, argument));
        Assert.Equal(depth, facts.Depth);
    }

    [Fact]
    public void AnyOtherValueIsNot()
    {
        Assert.Null(Select(new(new TypeFact(Square, IsExact: true)), Circle));
        Assert.Null(Select(new(new TypeFact(Square, IsExact: false)), Square));
        Assert.Null(Select(new(null), Square));
    }

    [Fact]
    public void ACalleeThatComparesNothingLeavesTheCallersTypesUnread() => Assert.Null(
        new ExactArgumentTypeSelector(new Finds(), new Facts(new TypeFact(Square, IsExact: true)))
            .Select(new(static () => throw new InvalidOperationException()), 7, Callee, 1));

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var facts = new Facts(null);
        var selector = new ExactArgumentTypeSelector(new Finds(), facts);

        Assert.Throws<ArgumentNullException>(() => new ExactArgumentTypeSelector(null!, facts));
        Assert.Throws<ArgumentNullException>(() => new ExactArgumentTypeSelector(new Finds(), null!));
        Assert.Throws<ArgumentNullException>(() => selector.Select(null!, 7, Callee, 1));
        Assert.Throws<ArgumentNullException>(() => selector.Select(Types(), 7, null!, 1));
    }

    private static CliTypeIdentity? Select(Facts facts, params CliTypeIdentity[] compared) =>
        new ExactArgumentTypeSelector(new Finds(compared), facts).Select(Types(), 7, Callee, 1);

    private static Lazy<TypeFactBody> Types() => new(static () => null!);

    private sealed class Finds(params CliTypeIdentity[] compared) : IArgumentTypeTestFinder
    {
        public ImmutableArray<CliTypeIdentity> Find(MethodInstanceModel callee, int argument) => [.. compared];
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
