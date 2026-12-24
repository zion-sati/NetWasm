// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GuardedDivisors.GuardedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GuardedDivisors;

using Code = (CilOperation Operation, CilOperand? Operand);
using Slot = (bool Argument, int Index);

// The prover composed of its actors proves the division a test of its divisor guards, and only that one.
public sealed class GuardedDivisorProverFactoryTests
{
    [Fact]
    public void TheComposedProverProvesTheGuardedDivision()
    {
        var prover = GuardedDivisorProverFactory.Create(Dominance());

        Assert.Equal([4], prover.Prove(Validated(Graph(Guarded)), new HashSet<int> { 4, 5 }));
    }

    [Fact]
    public void TheComposedProverProvesNothingWithoutATest()
    {
        var prover = GuardedDivisorProverFactory.Create(Dominance());

        Assert.Empty(prover.Prove(Validated(Graph([Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return)])),
            new HashSet<int> { 2 }));
    }

    [Fact]
    public void RejectsAMissingDominanceAnalyzer() =>
        Assert.Throws<ArgumentNullException>(() => GuardedDivisorProverFactory.Create(null!));
}
