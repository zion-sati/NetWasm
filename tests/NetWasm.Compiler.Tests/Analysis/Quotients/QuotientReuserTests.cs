// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Quotients;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Quotients;

public sealed class QuotientReuserTests
{
    private static readonly CilMethodBody Dividing = QuotientBodies.Body(
        [.. QuotientBodies.Apply(CilOperation.Divide), .. QuotientBodies.Apply(CilOperation.Remainder), QuotientBodies.Return]);
    private static readonly CilMethodBody Unsigned = QuotientBodies.Body(
        [.. QuotientBodies.Apply(CilOperation.RemainderUnsigned), QuotientBodies.Return]);

    private readonly Steps _steps = new();

    [Fact]
    public void WritesTheRemaindersThatCanBeReused()
    {
        Assert.Same(Steps.Written, Reuser().Rewrite(Dividing));
        Assert.Same(Dividing, _steps.Rewritten);
    }

    [Fact]
    public void ABodyWithoutARemainderOrWithTheReuseOffIsNotAnalyzed()
    {
        var plain = QuotientBodies.Body([.. QuotientBodies.Apply(CilOperation.Divide), QuotientBodies.Return]);
        Assert.Same(plain, Reuser().Rewrite(plain));
        Assert.Same(Dividing, Reuser(enabled: false).Rewrite(Dividing));
        Assert.Equal(0, _steps.Validations);
        Assert.Throws<ArgumentNullException>(() => Reuser().Rewrite(null!));
    }

    // No division shares a key with a remainder, so the paths are not searched.
    [Fact]
    public void ARemainderNoDivisionMatchesKeepsItsDivision()
    {
        Assert.Same(Unsigned, Reuser().Rewrite(Unsigned));
        Assert.Equal((1, 0), (_steps.Validations, _steps.Searches));
    }

    [Fact]
    public void ABodyWithNothingToReuseIsKept()
    {
        _steps.Reused = [];
        Assert.Same(Dividing, Reuser().Rewrite(Dividing));
        Assert.Equal(1, _steps.Searches);
    }

    private QuotientReuser Reuser(bool enabled = true) =>
        new(new ControlFlowGraphBuilderFactory().Create(), _steps, _steps, _steps, _steps, enabled);

    private sealed class Steps : ITypedStackValidator, IQuotientCandidateReader, IReusableRemainderFinder, IQuotientReuseWriter
    {
        public static readonly CilMethodBody Written = QuotientBodies.Body(QuotientBodies.Return);

        public IReadOnlyCollection<int> Reused { get; set; } = [6];

        public int Validations { get; private set; }

        public int Searches { get; private set; }

        public CilMethodBody? Rewritten { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Validations++;
            return QuotientBodies.Validated(graph.MethodBody);
        }

        public QuotientCandidates Read(ValidatedControlFlowGraph controlFlow) => QuotientBodies.Candidates(controlFlow.Graph.MethodBody);

        public IReadOnlyCollection<int> Find(ControlFlowGraph graph, QuotientCandidates candidates)
        {
            Searches++;
            return Reused;
        }

        public CilMethodBody Write(CilMethodBody body, QuotientCandidates candidates, IReadOnlyCollection<int> reused)
        {
            Assert.Same(Reused, reused);
            Rewritten = body;
            return Written;
        }
    }
}
