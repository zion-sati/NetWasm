// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class OriginStackAlignerTests
{
    private readonly OriginStackAligner _aligner = new();

    [Fact]
    public void LeavesOriginsInStepWithTheStack()
    {
        List<ValueOrigin> origins = [Read(1)];
        Dictionary<int, ValueOrigin> copies = new() { [2] = Read(1) };

        _aligner.Align(origins, copies, new Dictionary<int, ValueOrigin>(), [CliValueKind.I4]);

        Assert.Equal(Read(1), Assert.Single(origins));
        Assert.Single(copies);
    }

    [Fact]
    public void LosesTheOriginsAndCopiesButNotTheSeedWhereTheCountsDiffer()
    {
        List<ValueOrigin> origins = [Read(1)];
        Dictionary<int, ValueOrigin> copies = new() { [2] = Read(1) };
        Dictionary<int, ValueOrigin> seed = new() { [At] = Sum(Start, Counter) };

        _aligner.Align(origins, copies, seed, [CliValueKind.I4, CliValueKind.I4]);

        Assert.Equal([ValueOrigin.Unknown, ValueOrigin.Unknown], origins);
        Assert.Equal(At, Assert.Single(copies).Key);
    }
}
