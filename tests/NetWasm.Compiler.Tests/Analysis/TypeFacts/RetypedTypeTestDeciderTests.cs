// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

// Where a reference may hold an object that is none of its type, only an exact class decides a test.
public sealed class RetypedTypeTestDeciderTests
{
    [Theory]
    [InlineData((int)TypeTestAnswer.Never, false, true, (int)TypeTestAnswer.Unknown)]
    [InlineData((int)TypeTestAnswer.Always, false, true, (int)TypeTestAnswer.Unknown)]
    [InlineData((int)TypeTestAnswer.Unknown, false, true, (int)TypeTestAnswer.Unknown)]
    [InlineData((int)TypeTestAnswer.Never, true, true, (int)TypeTestAnswer.Never)]
    [InlineData((int)TypeTestAnswer.Never, false, false, (int)TypeTestAnswer.Never)]
    [InlineData((int)TypeTestAnswer.Always, false, false, (int)TypeTestAnswer.Always)]
    public void ADeclaredTypeInDoubtDecidesNothing(int known, bool exact, bool doubted, int answer) =>
        Assert.Equal((TypeTestAnswer)answer, new RetypedTypeTestDecider(new Decider((TypeTestAnswer)known), doubted ? new RetypedReferences(Text) : new RetypedReferences())
            .Decide(new(Text, exact), Anything));

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new RetypedTypeTestDecider(null!, new RetypedReferences()));
        Assert.Throws<ArgumentNullException>("retypedReferences", () => new RetypedTypeTestDecider(new Decider(TypeTestAnswer.Never), null!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheRulesOfAProgramAskForTheTypesInDoubt(bool doubted)
    {
        var retyped = doubted ? new RetypedReferences(Class("Dog")) : new RetypedReferences();
        var definitions = new Definitions();

        var decider = TypeFactRuleFactory.Decider(definitions, new Relations(), new UndeclaredCastableClassifier(), retyped);
        var classes = TypeFactRuleFactory.UnextendedClasses([], definitions, new Identities(), new Bases(), retyped);

        Assert.Equal(doubted ? TypeTestAnswer.Unknown : TypeTestAnswer.Never, decider.Decide(new(Class("Dog"), IsExact: false), Class("Car")));
        Assert.Equal(!doubted, classes.IsSole(Class("Dog")));
    }

    private sealed class Decider(TypeTestAnswer answer) : ITypeTestDecider
    {
        public TypeTestAnswer Decide(TypeFact fact, CliTypeIdentity target) => answer;
    }

    private sealed class Identities : ITypeIdentityResolver
    {
        public CliTypeIdentity GetTypeIdentity(EntityKey key) => throw new NotSupportedException();
    }

    private sealed class Bases : IBaseTypeIdentityResolver
    {
        public CliTypeIdentity? GetBaseTypeIdentity(CliTypeIdentity type) => throw new NotSupportedException();
    }
}
