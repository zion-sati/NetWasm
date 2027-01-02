// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

// ManagedByRefAnalysisFactoryTests has what a replaceable method is taken to do; here, what is asked and refused.
public sealed class ReplaceableMethodEffectsTests
{
    private static readonly AssemblyMethodClassifier Replaceable =
        new(new HashSet<string> { ByRefFixtures.Empty().Method.Definition.Key.Assembly.Name });
    private static readonly ByRefArgumentFinder Arguments = new(new ArgumentTypeReader());
    private static readonly IByRefBodyAnalyzer Bodies = ByRefBodyAnalyzerFactory.Create(new Methods(), new NoIntrinsics());

    [Fact]
    public void AMethodNoPatchReplacesIsReadAsItIs()
    {
        var request = ByRefFixtures.Request(ByRefFixtures.Empty()) with { Candidates = [0] };

        Assert.Equal(Arguments.Find(request.Method), new ReplaceableMethodArgumentFinder(new NoReplaceableMethods(), Arguments).Find(request.Method));
        Assert.Empty(new ReplaceableMethodBodyAnalyzer(new NoReplaceableMethods(), Bodies).Analyze(request).Effects.WrittenArguments);
        Assert.Equal([0], new ReplaceableMethodBodyAnalyzer(Replaceable, Bodies).Analyze(request).Effects.WrittenArguments);
    }

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        Assert.Throws<ArgumentNullException>("methods", () => new ReplaceableMethodArgumentFinder(null!, Arguments));
        Assert.Throws<ArgumentNullException>("inner", () => new ReplaceableMethodArgumentFinder(Replaceable, null!));
        Assert.Throws<ArgumentNullException>("method", () => new ReplaceableMethodArgumentFinder(Replaceable, Arguments).Find(null!));
        Assert.Throws<ArgumentNullException>("methods", () => new ReplaceableMethodBodyAnalyzer(null!, Bodies));
        Assert.Throws<ArgumentNullException>("inner", () => new ReplaceableMethodBodyAnalyzer(Replaceable, null!));
        Assert.Throws<ArgumentNullException>("request", () => new ReplaceableMethodBodyAnalyzer(Replaceable, Bodies).Analyze(null!));
    }

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
