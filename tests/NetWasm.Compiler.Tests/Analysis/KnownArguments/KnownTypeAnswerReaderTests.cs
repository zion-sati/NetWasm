// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownTypeAnswerReaderTests
{
    private static readonly MethodInstanceModel Callee = Method("Callee", 10, 3, returns: false);

    // The callee's argument 1 is tested for three types; the kit's Square is an IShape, no Circle, and unknown for Point.
    [Fact]
    public void TheDeclaredTypeAnswersTheTestsItDecides()
    {
        var facts = new Facts(new TypeFact(Square, IsExact: true));

        Assert.Equal(Answers((Circle, false), (Shape, true)), Reader(facts, Circle, Point, Shape).Read(Body(), 7, Callee, 1, held: null));
        Assert.Equal((7, 1), (facts.Consumer, facts.Depth));
    }

    // What the caller's own copy knows of the argument comes first, and stands where the declared type says nothing.
    [Fact]
    public void TheAnswersHeldComeFirst()
    {
        var held = Answers((Circle, true), (Square, true));

        Assert.Equal(Answers((Circle, true), (Shape, true)),
            Reader(new(new TypeFact(Square, IsExact: true)), Circle, Shape).Read(Body(), 7, Callee, 1, held));
        Assert.Equal(Answers((Circle, true)), Reader(new(null), Circle, Shape).Read(Body(), 7, Callee, 1, held));
    }

    [Fact]
    public void NothingDecidedIsNoValue()
    {
        Assert.Null(Reader(new(new TypeFact(Square, IsExact: true)), Point).Read(Body(), 7, Callee, 1, held: null));
        Assert.Null(Reader(new(null), Shape).Read(Body(), 7, Callee, 1, held: null));
        // A callee that tests nothing: the caller's types are not read.
        Assert.Null(Reader(new(null)).Read(new(() => throw new InvalidOperationException()), 7, Callee, 1, held: null));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var facts = new Facts(null);
        var reader = Reader(facts);

        Assert.Throws<ArgumentNullException>(() => new KnownTypeAnswerReader(null!, facts, new TypeTests()));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeAnswerReader(new Finds(), null!, new TypeTests()));
        Assert.Throws<ArgumentNullException>(() => new KnownTypeAnswerReader(new Finds(), facts, null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, 0, Callee, 0, null));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Body(), 0, null!, 0, null));
    }

    private static KnownTypeAnswerReader Reader(Facts facts, params CliTypeIdentity[] tested) => new(new Finds(tested), facts, new TypeTests());

    private static Lazy<TypeFactBody> Body() => new(static () => null!);

    private sealed class Finds(params CliTypeIdentity[] tested) : IArgumentTypeTestFinder
    {
        public ImmutableArray<CliTypeIdentity> Find(MethodInstanceModel callee, int argument) => [.. tested];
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
