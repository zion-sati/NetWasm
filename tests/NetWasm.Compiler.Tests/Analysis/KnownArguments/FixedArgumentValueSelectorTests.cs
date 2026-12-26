// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class FixedArgumentValueSelectorTests
{
    private static readonly MethodInstanceModel Callee = Method("Callee", 10, 3, returns: false);
    private static readonly KnownTypeAnswers Answered = Answers((Shape, true));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AKnownValueIsFixedWhereTheCalleeProfits(bool profits)
    {
        var collaborators = new Collaborators { Value = KnownNull.Instance, Profit = profits, Answer = Answered };

        Assert.Equal(profits ? KnownNull.Instance : null, Select(collaborators, producer: 4));
        Assert.Equal(["value 4", "profits Callee 1"], collaborators.Asked);
    }

    // A value nothing is known of, one no single instruction pushes, and one the caller's own copy has answers for.
    [Fact]
    public void AnyOtherValueIsFixedToTheAnswersOfItsTypeTests()
    {
        var unknown = new Collaborators { Answer = Answered };
        var joined = new Collaborators { Value = KnownNull.Instance, Answer = Answered };
        var held = new Collaborators { Value = Answers((Circle, false)), Answer = Answered };

        Assert.Same(Answered, Select(unknown, producer: 4));
        Assert.Same(Answered, Select(joined, producer: null));
        Assert.Same(Answered, Select(held, producer: 4));

        Assert.Equal(["value 4", "class 7 Callee 1", "answers 7 Callee 1 of "], unknown.Asked);
        Assert.Equal(["class 7 Callee 1", "answers 7 Callee 1 of "], joined.Asked);
        Assert.Equal(["value 4", "class 7 Callee 1", $"answers 7 Callee 1 of {held.Value!.CanonicalText}"], held.Asked);
        Assert.Null(Select(new Collaborators(), producer: 4));
    }

    // Its class says more than any answer: of a value nothing is known of, and of one the caller's own copy knows the class
    // of, whose fact the types carry. A callee that profits from the value itself gets that.
    [Fact]
    public void AnyOtherValuesClassComesBeforeTheAnswers()
    {
        var unknown = new Collaborators { Exact = Square, Answer = Answered };
        var held = new Collaborators { Value = new KnownObjectOrNull(Circle), Answer = Answered };
        var known = new Collaborators { Value = KnownNull.Instance, Profit = true, Exact = Square };

        Assert.Equal(new KnownObjectOrNull(Square), Select(unknown, producer: 4));
        Assert.Same(Answered, Select(held, producer: 4));
        Assert.Same(KnownNull.Instance, Select(known, producer: 4));

        Assert.Equal(["value 4", "class 7 Callee 1"], unknown.Asked);
        Assert.Equal(["value 4", "class 7 Callee 1", "answers 7 Callee 1 of "], held.Asked);
        Assert.Equal(["value 4", "profits Callee 1"], known.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var all = new Collaborators();
        var selector = new FixedArgumentValueSelector(all, all, all, all);

        Assert.Throws<ArgumentNullException>(() => new FixedArgumentValueSelector(null!, all, all, all));
        Assert.Throws<ArgumentNullException>(() => new FixedArgumentValueSelector(all, null!, all, all));
        Assert.Throws<ArgumentNullException>(() => new FixedArgumentValueSelector(all, all, null!, all));
        Assert.Throws<ArgumentNullException>(() => new FixedArgumentValueSelector(all, all, all, null!));
        Assert.Throws<ArgumentNullException>(() => selector.Select(null!, Types(), new(7, Callee, 1, 4)));
        Assert.Throws<ArgumentNullException>(() => selector.Select(Read(), null!, new(7, Callee, 1, 4)));
    }

    private static KnownValue? Select(Collaborators all, int? producer) =>
        new FixedArgumentValueSelector(all, all, all, all).Select(Read(), Types(), new(7, Callee, 1, producer));

    private static KnownValueBody Read() => Analyzed(Body(Callee, Row(CilOperation.Return, 0)));

    private static Lazy<TypeFactBody> Types() => new(static () => throw new InvalidOperationException("The types were read."));

    private sealed class Collaborators : IKnownArgumentValueReader, IKnownArgumentProfitClassifier, IExactArgumentTypeSelector,
        IKnownTypeAnswerReader
    {
        internal KnownValue? Value { get; init; }

        internal bool Profit { get; init; }

        internal CliTypeIdentity? Exact { get; init; }

        internal KnownTypeAnswers? Answer { get; init; }

        internal List<string> Asked { get; } = [];

        public KnownValue? Read(KnownValueBody body, int producer)
        {
            Asked.Add($"value {producer}");
            return Value;
        }

        public bool Profits(MethodInstanceModel callee, int argument, KnownValue value)
        {
            Asked.Add($"profits {callee.Definition.Name} {argument}");
            return Profit;
        }

        public CliTypeIdentity? Select(Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument)
        {
            Asked.Add($"class {call} {callee.Definition.Name} {argument}");
            return Exact;
        }

        public KnownTypeAnswers? Read(
            Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument, KnownTypeAnswers? held)
        {
            Asked.Add($"answers {call} {callee.Definition.Name} {argument} of {held?.CanonicalText}");
            return Answer;
        }
    }
}
