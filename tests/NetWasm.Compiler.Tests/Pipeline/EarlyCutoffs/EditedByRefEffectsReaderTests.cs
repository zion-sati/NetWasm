// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// An edited method keeps its by-ref effects when it has the last compile's and reads none of its own through a call cycle.
public sealed class EditedByRefEffectsReaderTests
{
    private static readonly MethodInstanceModel Method = EditedMethodFixtures.Method(0x06000001);
    private static readonly ManagedByRefMethodEffects Kept = new([0], [1], [2]);

    [Fact]
    public void EffectsAsBeforeAreRead()
    {
        Assert.True(Read(Kept, Kept).Holds(out var effects, out _));
        Assert.Equal(Kept, Assert.Single(effects.ByMethod).Value);
    }

    [Fact]
    public void AMethodTheLastCompileFoundNoEffectsOfHasNone() =>
        Assert.True(Read(ManagedByRefMethodEffects.Empty, null).Holds(out _, out _));

    public static TheoryData<int[], int[], int[]> Changes => new()
    {
        { [], [1], [2] }, { [0], [], [2] }, { [0], [1], [] },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void EachKindOfEffectIsCompared(int[] written, int[] escaped, int[] returned)
    {
        Assert.False(Read(new([.. written], [.. escaped], [.. returned]), Kept).Holds(out _, out var obstacle));
        Assert.Equal($"{Method.CanonicalName} changed its by-ref effects", obstacle);
    }

    [Fact]
    public void AMethodThatReachesItselfReadsItsOwnEffects()
    {
        Assert.False(Read(Kept, Kept, "Callee").Holds(out _, out var obstacle));
        Assert.Equal($"{Method.CanonicalName} reads its by-ref effects back through a call cycle", obstacle);
    }

    // The program has the effects its callers assume of it, whatever its code does now.
    [Fact]
    public void AnAppendedMethodKeepsTheEffectsItIsAssumedToHave()
    {
        Assert.True(Read(ManagedByRefMethodEffects.Empty, Kept, appended: true, "Callee").Holds(out var effects, out _));
        Assert.Same(Kept, Assert.Single(effects.ByMethod).Value);
    }

    private static CutoffFinding<EditedByRefEffects> Read(ManagedByRefMethodEffects now, ManagedByRefMethodEffects? before,
        params string[] callees) => Read(now, before, appended: false, callees);

    private static CutoffFinding<EditedByRefEffects> Read(ManagedByRefMethodEffects now, ManagedByRefMethodEffects? before, bool appended,
        params string[] callees)
    {
        var effects = new Dictionary<string, ManagedByRefMethodEffects>();
        if (before is not null) effects[Method.CanonicalName] = before;
        var program = new UnitProgramFacts([], new Dictionary<EntityKey, string> { [Method.Definition.Key] = Method.CanonicalName },
            new HashSet<string> { "Constructed" }, effects, new Dictionary<string, ImmutableArray<string>> { ["Callee"] = [Method.CanonicalName] });
        return new EditedByRefEffectsReader(new Summarizers(new(now, [.. callees])))
            .Read(EditedMethodFixtures.Written(EditedMethodFixtures.Edited(EditedMethodFixtures.Analysis(Method)), appended ? [Method] : []), program, EditedMethodFixtures.Metadata(), new NoReplaceableMethods());
    }

    private sealed class Summarizers(ManagedByRefMethodSummary summary) : IManagedByRefMethodSummarizerFactory, IManagedByRefMethodSummarizer
    {
        public IManagedByRefMethodSummarizer Create(IMethodRepository methods, IRuntimeIntrinsicRegistry intrinsics,
            IReplaceableMethodClassifier replaceable)
        {
            Assert.IsType<NoReplaceableMethods>(replaceable);
            return this;
        }

        public ManagedByRefMethodSummary Summarize(ManagedByRefMethodSummaryRequest request)
        {
            Assert.Equal(Method.CanonicalName, request.Identity);
            Assert.True(request.Methods.SetEquals([Method.CanonicalName, "Constructed"]));
            return summary;
        }
    }
}
