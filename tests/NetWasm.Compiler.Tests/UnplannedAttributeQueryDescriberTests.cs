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

    [Fact]
    public void AnUnresolvedQuerySaysTheCompileCannotResolveIt()
    {
        var report = Describe(new AttributeQueryFallback(AttributeQueryFallbackKind.Unresolved));

        Assert.Equal(("Fixtures.Owner::Holder", 4, "calls Fixtures.Owner::GetCustomAttributes"),
            (report.Method, report.IlOffset, report.Query));
        Assert.Equal("the compile cannot resolve its target and filter", report.Reason);
        Assert.Equal("Pass a target and a filter the compile knows.", report.Remedy);
        Assert.Equal("the query throws PlatformNotSupportedException when reached", report.Outcome);
    }

    [Fact]
    public void AQueryATargetAnswersItselfNamesTheClassThatDoes()
    {
        var report = Describe(new AttributeQueryFallback(AttributeQueryFallbackKind.MemberTarget) { AnsweringType = Owner });

        Assert.Contains("such as the program's Fixtures.Owner", report.Outcome, StringComparison.Ordinal);
    }

    private static UnplannedAttributeQuery Describe(AttributeQueryFallback fallback)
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
        return new UnplannedAttributeQueryDescriber(new Symbols()).Describe(body, reference, fallback);
    }

    private static MethodInstanceModel Method(string name, int token)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), []);
        return new(new(new(Assembly, token), new(Assembly, 0x02000001), name, true, signature, 0), Owner, [], signature);
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => "Fixtures.Owner";

        public string Format(MethodDefinitionModel method) => $"Fixtures.Owner::{method.Name}";
    }
}
