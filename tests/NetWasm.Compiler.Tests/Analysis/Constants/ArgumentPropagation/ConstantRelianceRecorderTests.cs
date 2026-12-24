// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ConstantRelianceRecorderTests
{
    [Fact]
    public void KeepsOnlyWhatEverySpecializationOfAMethodReliedOn()
    {
        var relied = new Dictionary<string, HashSet<ScalarConstant>?[]>(StringComparer.Ordinal);
        var recorder = new ConstantRelianceRecorder();
        HashSet<ScalarConstant>?[] earlier = [Set(1, 2), null, Set(3), null];

        recorder.Record(relied, "m", earlier);
        recorder.Record(relied, "m", [Set(2, 5), Set(9), null, null, Set(7)]);

        var kept = relied["m"];
        Assert.Equal([2], Values(kept[0]));
        Assert.Equal([9], Values(kept[1]));
        Assert.Equal([3], Values(kept[2]));
        Assert.NotSame(earlier[2], kept[2]);
        Assert.Null(kept[3]);
        Assert.Equal([7], Values(kept[4]));
    }
}
