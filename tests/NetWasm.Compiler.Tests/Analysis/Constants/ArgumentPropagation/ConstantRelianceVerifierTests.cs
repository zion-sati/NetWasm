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

public sealed class ConstantRelianceVerifierTests
{
    private static readonly ScalarConstant Text =
        new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
    private static readonly ScalarConstant Number =
        new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("int32", CliValueKind.I4, isValueType: true));
    private static readonly ScalarConstant Several = new ScalarConstant.ObjectOfSeveralTypes();
    private static readonly ScalarConstant NotNull = new ScalarConstant.NonNull();

    private static readonly ManagedMethodBody[] Bodies = [.. Enumerable.Range(1, 4).Select(token => Echo(token))];
    private static readonly ConstantRelianceVerifier Verifier = new();

    private static Dictionary<string, HashSet<ScalarConstant>?[]> Relied(int body, params HashSet<ScalarConstant>?[] sets) =>
        new(StringComparer.Ordinal) { [Bodies[body].Method.CanonicalName] = sets };

    private static void Verify(Dictionary<string, HashSet<ScalarConstant>?[]> relied, HashSet<ScalarConstant>?[]?[] inputs,
        ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] targets, bool[]? open = null) =>
        Verifier.Verify(relied, Bodies, open ?? new bool[4], inputs, calls, targets);

    [Fact]
    public void AcceptsWhatItNeedNotCheckOrWhatWasReliedOn()
    {
        ImmutableArray<ConstantCallEvaluation>[] calls = [[], [], [], []];
        int[]?[][] targets = [[], [], [], []];
        HashSet<ScalarConstant>?[]?[] inputs = [[Set(1), null, Set(2), Set(9)], null, [Set(8)], [Set(1)]];

        Verify([], [], [], []);
        Verify(Relied(0, Set(1), Set(1), null), inputs, calls, targets);
        Verify(Relied(1, Set(1)), inputs, calls, targets);
        Verify(Relied(2, Set(1)), inputs, calls, targets, [false, false, true, false]);
        // A body nothing relied on is passed over.
        Verify(Relied(3, Set(1)), inputs, calls, targets);
    }

    [Fact]
    public void NamesTheBodiesThatPassAValueNoSpecializationSaw()
    {
        var callee = Bodies[1].Method;
        var message = Assert.Throws<InvalidOperationException>(() => Verify(Relied(1, Set(1)), [null, [Set(1, 2)], null, null],
            [
                // A call that passes the value, one of another body's method and one with too few arguments.
                [Call(callee, Int(2)), Call(callee, Int(2)), Call(callee, Int(2)), Call(callee)],
                [],
                // Passes on its parameter 0, which body 3's call passes.
                [Call(callee, (ScalarConstant?)null) with { ForwardedParameters = [0] }, Call(callee, (ScalarConstant?)null),
                    Call(callee, (ScalarConstant?)null) with { ForwardedParameters = [-1] }],
                [Call(Bodies[2].Method, Int(2))],
            ],
            [[[1], null, [0], [1]], [], [[1], [1], [1]], [[2]]])).Message;

        Assert.Contains($"'{callee.CanonicalName}' on parameter 0 being one of [", message);
        Assert.Contains($"'{Bodies[0].Method.CanonicalName}' passes it", message);
        Assert.Contains($"'{Bodies[2].Method.CanonicalName}' passes on its parameter 0 ('{Bodies[3].Method.CanonicalName}' passes it)", message);
    }

    [Fact]
    public void FollowsAForwardedParameterOnlyAFewLevelsAndSaysSoWhenNoCallPasses()
    {
        var callee = Bodies[1].Method;
        var forward = Call(callee, (ScalarConstant?)null) with { ForwardedParameters = [0] };

        var looped = Assert.Throws<InvalidOperationException>(() => Verify(Relied(1, Set(1)), [null, [Set(2)], null, null],
            [[], [forward], [], []], [[], [[1]], [], []])).Message;
        var none = Assert.Throws<InvalidOperationException>(() => Verify(Relied(1, Set(1)), [null, [Set(2)], null, null],
            [[], [], [], []], [[], [], [], []])).Message;

        Assert.Equal(4, looped.Split("passes on its parameter 0").Length - 1);
        Assert.Contains("no body's call passes it", none);
    }

    [Fact]
    public void AnObjectKnownLessOfIsNoOtherValueButOneOfAnotherClassIs()
    {
        var callee = Bodies[1].Method;
        int[]?[][] targets = [[[1]], [], [], []];

        Verify(Relied(1, [NotNull]), [null, [[Several]], null, null], [[Call(callee, Several)], [], [], []], targets);
        Verify(Relied(1, [Text]), [null, [[NotNull]], null, null], [[Call(callee, NotNull)], [], [], []], targets);

        var other = Assert.Throws<InvalidOperationException>(() => Verify(Relied(1, [Text]), [null, [[Several]], null, null],
            [[Call(callee, Number)], [], [], []], targets)).Message;
        Assert.Contains($"'{Bodies[0].Method.CanonicalName}' passes it", other);
        Assert.Throws<InvalidOperationException>(() => Verify(Relied(1, [Text]), [null, [[Number]], null, null],
            [[Call(callee, Number)], [], [], []], targets));
    }
}
