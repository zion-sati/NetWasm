// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class CalledFunctionItemReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly MethodInstanceModel Callee = Method(0x06000002);

    [Fact]
    public void ACallOfAMethodThatHasAFunctionIsHeld()
    {
        var instance = Instantiation(0x06000003);

        Assert.Equal([CalledMethods.ItemOf(Callee), CalledMethods.ItemOf(instance)],
            new CalledFunctionItemReader(new CalledMethods(Caller, Callee, instance)).Read(
                EditedMethodFixtures.Analysis(Caller), NoSites, Program(Callee, instance), EditedMethodFixtures.Metadata()));
    }

    // A virtual call is one item however many overrides it may run.
    [Fact]
    public void ACallThatMayRunAMethodWithoutAFunctionIsNot()
    {
        var item = CalledMethods.ItemOf(Callee);
        var calls = new Dispatched(new(item, Callee.Definition), new(item, Caller.Definition));

        Assert.Equal([item], new CalledFunctionItemReader(calls).Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(Caller, Callee), EditedMethodFixtures.Metadata()));
        Assert.Empty(new CalledFunctionItemReader(calls).Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(Callee), EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new CalledFunctionItemReader(new CalledMethods());

        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(), null!));
        Assert.Throws<ArgumentNullException>("calls", () => new CalledFunctionItemReader(null!));
    }

    private sealed class Dispatched(params CalledMethod[] calls) : ICalledMethodReader
    {
        public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata) => calls;
    }
}
