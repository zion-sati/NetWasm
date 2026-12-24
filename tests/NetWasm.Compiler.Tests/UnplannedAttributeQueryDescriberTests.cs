// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An NW1019 report names the holder and the query, says why the compile kept the query and what it does when reached,
// and what would let the compile answer it. A query whose target and filter the compile cannot resolve says so; one
// whose target answers it itself names the program's class that does.
public sealed class UnplannedAttributeQueryDescriberTests
{
    private static readonly AssemblyIdentity Assembly = new("Describer");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", false);

    // The report names the holder, where the query is, and the words of the query, the reason, the outcome and the remedy
    // that its collaborators give for the reference and the fallback it was handed.
    [Fact]
    public void AssemblesTheReportFromTheHolderTheQueryAndTheExplanation()
    {
        var phrases = new FixedPhrase("calls a query");
        var explanations = new FixedExplanation(new("a reason", "an outcome", "a remedy"));
        var fallback = new AttributeQueryFallback(AttributeQueryFallbackKind.Unresolved);
        var (body, reference) = Fixture();

        var report = new UnplannedAttributeQueryDescriber(new Symbols(), phrases, explanations)
            .Describe(body, reference, fallback);

        Assert.Equal(new UnplannedAttributeQuery(
            "Fixtures.Owner::Holder", 4, "calls a query", "a reason", "an outcome", "a remedy"), report);
        Assert.Same(reference, phrases.Asked);
        Assert.Same(fallback, explanations.Asked);
    }

    [Fact]
    public void RejectsAMissingArgumentOrCollaborator()
    {
        var describer = new UnplannedAttributeQueryDescriber(
            new Symbols(), new FixedPhrase("q"), new FixedExplanation(new("r", "o", "m")));
        var (body, reference) = Fixture();
        var fallback = new AttributeQueryFallback(AttributeQueryFallbackKind.Unresolved);

        Assert.Throws<ArgumentNullException>(() => describer.Describe(null!, reference, fallback));
        Assert.Throws<ArgumentNullException>(() => describer.Describe(body, null!, fallback));
        Assert.Throws<ArgumentNullException>(() => describer.Describe(body, reference, null!));
        Assert.Throws<ArgumentNullException>(() => new UnplannedAttributeQueryDescriber(
            null!, new FixedPhrase("q"), new FixedExplanation(new("r", "o", "m"))));
        Assert.Throws<ArgumentNullException>(() => new UnplannedAttributeQueryDescriber(
            new Symbols(), null!, new FixedExplanation(new("r", "o", "m"))));
        Assert.Throws<ArgumentNullException>(() => new UnplannedAttributeQueryDescriber(
            new Symbols(), new FixedPhrase("q"), null!));
    }

    private static (ManagedMethodBody Body, AttributeQueryReference Reference) Fixture()
    {
        var holder = Method("Holder", 1);
        var query = Method("GetCustomAttributes", 2);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(new CilMethodBody(holder.Definition, 1, [],
            [new(0, 1, CilOperation.Return, new CilOperand.None())])
        { MethodInstance = holder });
        var body = new ManagedMethodBody(holder, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reference = new AttributeQueryReference(new CilInstruction(4, 9, CilOperation.Call, new CilOperand.MethodInstance(query)),
            query, null, null);
        return (body, reference);
    }

    private static MethodInstanceModel Method(string name, int token)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), []);
        return new(new(new(Assembly, token), new(Assembly, 0x02000001), name, true, signature, 0), Owner, [], signature);
    }

    private sealed class FixedPhrase(string phrase) : IAttributeQueryPhraser
    {
        public AttributeQueryReference? Asked { get; private set; }

        public string Phrase(AttributeQueryReference reference)
        {
            Asked = reference;
            return phrase;
        }
    }

    private sealed class FixedExplanation(AttributeQueryFallbackExplanation explanation) : IAttributeQueryFallbackExplainer
    {
        public AttributeQueryFallback? Asked { get; private set; }

        public AttributeQueryFallbackExplanation Explain(AttributeQueryFallback fallback)
        {
            Asked = fallback;
            return explanation;
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => "Fixtures.Owner";

        public string Format(MethodDefinitionModel method) => $"Fixtures.Owner::{method.Name}";
    }
}
