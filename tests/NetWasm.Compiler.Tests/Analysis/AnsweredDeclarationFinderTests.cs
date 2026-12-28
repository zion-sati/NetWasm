// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class AnsweredDeclarationFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("Tests");
    private static readonly CliTypeIdentity Contract = Type("Contract"), Foreign = Type("Foreign"), First = Type("A"), Second = Type("B"), Abstract = Type("C");
    private static readonly MethodInstanceModel Run = Method(Contract, 2, "Run"), Again = Method(Contract, 3, "Again"), Elsewhere = Method(Foreign, 4, "Elsewhere");

    // Objects of the types are no Foreign, and an abstract class has none.
    [Fact]
    public void AMethodComesWithTheAnswerOfEachTypeThatHasOne()
    {
        var found = Finder().Find([Run, Elsewhere, Again, Run], [Second, Abstract, First]);

        Assert.Equal([Run, Again], found.Select(static answered => answered.Declaration));
        Assert.All(found, static answered => Assert.Equal([First, Second], answered.Targets.Select(static target => target.ReceiverType)));
        Assert.Empty(Finder().Find([Run], [Abstract]));
        Assert.Empty(Finder().Find([Run], []));
        Assert.Empty(Finder().Find([], [First]));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var candidates = new DispatchCandidateIndexFactory(new Relationships(), UnboundedTypeRelationshipKeys.Instance);

        Assert.Throws<ArgumentNullException>("candidates", static () => new AnsweredDeclarationFinder(null!, new Answers()));
        Assert.Throws<ArgumentNullException>("targets", () => new AnsweredDeclarationFinder(candidates, null!));
        Assert.Throws<ArgumentNullException>("declarations", static () => Finder().Find(null!, []));
        Assert.Throws<ArgumentNullException>("types", static () => Finder().Find([], null!));
    }

    private static AnsweredDeclarationFinder Finder() =>
        new(new DispatchCandidateIndexFactory(new Relationships(), UnboundedTypeRelationshipKeys.Instance), new Answers());

    private static MethodInstanceModel Method(CliTypeIdentity type, int token, string name)
    {
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 1), name, false, MethodSignatureModel.Create(CliValueKind.Void), 0) { IsVirtual = true };
        return new(definition, type, [], definition.Signature);
    }

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "Tests", name, isValueType: false);

    private sealed class Relationships : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(target == Contract ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
    }

    private sealed class Answers : IDispatchTargetResolver
    {
        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) => receiver == Abstract ? null : new(receiver, declaration);
    }
}
