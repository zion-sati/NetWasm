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
    private static readonly ScalarConstant Text =
        new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
    private static readonly ScalarConstant Number =
        new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("int32", CliValueKind.I4, isValueType: true));
    private static readonly ScalarConstant Several = new ScalarConstant.ObjectOfSeveralTypes();
    private static readonly ScalarConstant NotNull = new ScalarConstant.NonNull();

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

    [Fact]
    public void KeepsTheClassOneOfTheSpecializationsReliedOn()
    {
        var relied = new Dictionary<string, HashSet<ScalarConstant>?[]>(StringComparer.Ordinal);
        var recorder = new ConstantRelianceRecorder();

        recorder.Record(relied, "m", [[NotNull], [Text], [Text], [Several]]);
        recorder.Record(relied, "m", [[Text], [NotNull], [Number], [NotNull]]);

        var kept = relied["m"];
        Assert.Equal([Text], kept[0]!);
        Assert.Equal([Text], kept[1]!);
        Assert.Empty(kept[2]!);
        Assert.Equal(2, kept[3]!.Count);
    }
}
