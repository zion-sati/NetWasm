// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

// While one method is analyzed alone, its effects are its own as they stand, every other
// method's are as known, and a method of the program known for none has none; the view is
// looked up by method.
public sealed class KnownByRefEffectsTests
{
    [Fact]
    public void TheAnalyzedMethodsEffectsAreItsOwnAndOthersAreAsKnown()
    {
        var written = new ManagedByRefMethodEffects([0], [], []);
        var effects = new KnownByRefEffects("Self", new HashSet<string> { "Self", "Known", "Quiet" },
            new Dictionary<string, ManagedByRefMethodEffects> { ["Known"] = written })
        {
            Own = new([1], [], []),
        };

        Assert.Same(effects.Own, Known(effects, "Self"));
        Assert.Same(written, Known(effects, "Known"));
        Assert.Same(ManagedByRefMethodEffects.Empty, Known(effects, "Quiet"));
        Assert.False(effects.TryGetValue("Outside", out var outside));
        Assert.Null(outside);
    }

    private static ManagedByRefMethodEffects Known(KnownByRefEffects effects, string method)
    {
        Assert.True(effects.TryGetValue(method, out var known));
        return known;
    }
}
