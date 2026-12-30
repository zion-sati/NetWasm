// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class StructComparisonItemReaderTests
{
    private static readonly MethodInstanceModel Compares = Method(0x06000002), Other = Method(0x06000003);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(App, "", "Pair", true), Item = CliTypeIdentity.Named(App, "", "Item", false);

    [Fact]
    public void TheComparisonOfAStructIsHeld()
    {
        var hasher = new ProgramItemHasher();
        var compares = Call(Compares, Pair);
        var analysis = Calling(compares, Call(Other, Pair));

        Assert.Equal([hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(compares)), hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(analysis.Instructions.Methods[0]))], Read(analysis));
    }

    // It compares whatever object it is given then.
    [Fact]
    public void TheSameMethodCalledForAnotherObjectIsNotHeld()
    {
        Assert.Empty(Read(Calling(Call(Compares, null))));
        Assert.Empty(Read(Calling(Call(Compares, Item))));
        Assert.Single(Read(Calling(Call(Compares, Pair), Call(Compares, null))));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new StructComparisonItemReader(new Comparisons(), new ProgramItemHasher());

        Assert.Throws<ArgumentNullException>("comparisons", () => new StructComparisonItemReader(null!, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new StructComparisonItemReader(new Comparisons(), null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(Calling(), NoSites, Program(), null!));
    }

    private static IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis) =>
        new StructComparisonItemReader(new Comparisons(), new ProgramItemHasher()).Read(analysis, NoSites, Program(), EditedMethodFixtures.Metadata());

    private static ReachableMethodAnalysis Calling(params ManagedCallSite[] calls)
    {
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        return analysis with
        {
            Instructions = analysis.Instructions with { CallSites = [.. calls], Methods = [.. calls.Select(static call => new ReachabilityMethodReference(CilOperation.CallVirtual, call.Target))] },
        };
    }

    private static ManagedCallSite Call(MethodInstanceModel target, CliTypeIdentity? receiver) => new(default, default, new(target.CanonicalName), target, receiver);

    private sealed class Comparisons : IStructComparisonResolverFactory, IStructComparisonResolver
    {
        public IStructComparisonResolver Create(IRuntimeIntrinsicRegistry intrinsics) => this;

        public StructComparison? Resolve(MethodInstanceModel method) => method == Compares ? StructComparison.Equality : null;
    }
}
