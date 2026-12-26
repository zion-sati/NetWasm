// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Pipeline;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedByRefEffectsReaderTests
{
    private static readonly MethodInstanceModel Own = Method(0x06000001);
    private static readonly MethodInstanceModel New = Method(0x06000002);
    private static readonly ManagedByRefMethodEffects Effects = new([0], [1], [2]);

    // Of whatever assembly, a later edit may write it again without its callers.
    [Fact]
    public void OnlyAppendedMethodsAreReadAndAsReplaceable()
    {
        var read = new AppendedByRefEffectsReader(new Summarizers()).Read(Written(Edited(EditedMethodFixtures.Analysis(Own), EditedMethodFixtures.Analysis(New)), New), Program(Own), EditedMethodFixtures.Metadata());

        Assert.Equal(KeyValuePair.Create(New.CanonicalName, Effects), Assert.Single(read));
    }

    [Fact]
    public void AnEditThatAddsNoneReadsNothing() =>
        Assert.Empty(new AppendedByRefEffectsReader(new Summarizers()).Read(Written(Edited(EditedMethodFixtures.Analysis(Own))), Program(Own), EditedMethodFixtures.Metadata()));

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new AppendedByRefEffectsReader(new Summarizers());

        Assert.Throws<ArgumentNullException>("summarizers", () => new AppendedByRefEffectsReader(null!));
        Assert.Throws<ArgumentNullException>("written", () => reader.Read(null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(Written(Edited()), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(Written(Edited()), Program(), null!));
    }

    private sealed class Summarizers : IManagedByRefMethodSummarizerFactory, IManagedByRefMethodSummarizer
    {
        public IManagedByRefMethodSummarizer Create(IMethodRepository methods, IRuntimeIntrinsicRegistry intrinsics,
            IReplaceableMethodClassifier replaceable)
        {
            Assert.True(replaceable.IsReplaceable(New.Definition));
            return this;
        }

        public ManagedByRefMethodSummary Summarize(ManagedByRefMethodSummaryRequest request)
        {
            Assert.Equal(New.CanonicalName, request.Identity);
            return new(Effects, []);
        }
    }
}
