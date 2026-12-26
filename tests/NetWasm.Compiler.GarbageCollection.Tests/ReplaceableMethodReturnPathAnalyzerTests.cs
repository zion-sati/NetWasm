// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// Callers take a method a patch may replace to collect and return, whatever its body does now.
public sealed class ReplaceableMethodReturnPathAnalyzerTests
{
    private static readonly ManagedMethodBody Body = ByRefFixtures.Empty();
    private static readonly AssemblyMethodClassifier Replaceable =
        new(new HashSet<string> { Body.Method.Definition.Key.Assembly.Name });

    [Fact]
    public void OnlyAReplaceableMethodReturnsAfterRaisingWhateverItsBody()
    {
        var actual = new CollectionReturnPathAnalyzer().Analyze(Body);
        var assumed = new ReplaceableMethodReturnPathAnalyzer(Replaceable, new CollectionReturnPathAnalyzer()).Analyze(Body);

        Assert.False(actual.ReturnsAfterRaising);
        Assert.True(assumed.ReturnsAfterRaising);
        Assert.False(new ReplaceableMethodReturnPathAnalyzer(new NoReplaceableMethods(), new CollectionReturnPathAnalyzer())
            .Analyze(Body).ReturnsAfterRaising);
    }

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        Assert.Throws<ArgumentNullException>("methods", () => new ReplaceableMethodReturnPathAnalyzer(null!, new CollectionReturnPathAnalyzer()));
        Assert.Throws<ArgumentNullException>("inner", () => new ReplaceableMethodReturnPathAnalyzer(Replaceable, null!));
        Assert.Throws<ArgumentNullException>("method", () =>
            new ReplaceableMethodReturnPathAnalyzer(Replaceable, new CollectionReturnPathAnalyzer()).Analyze(null!));
    }
}
