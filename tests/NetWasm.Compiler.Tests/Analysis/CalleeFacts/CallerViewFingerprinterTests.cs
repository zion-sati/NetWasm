// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CalleeFacts;

using static Constants.ConstantRewriteTestSupport;

public sealed class CallerViewFingerprinterTests
{
    // A fact counts, and so does which reader gives it: two that say the same are two facts.
    [Fact]
    public void EveryFactAndItsReaderCount()
    {
        UInt128[] views = [View(), View("a"), View("b"), View("a", "b"), View("b", "a"), View(null, "a"), View("ab"), View("")];

        Assert.Equal(views.Length, views.Distinct().Count());
        Assert.Equal(View("a", null, "b"), View("a", null, "b"));
    }

    [Fact]
    public void NeedsItsReadersAndAMethod()
    {
        Assert.Throws<ArgumentNullException>("facts", () => new CallerViewFingerprinter(default));
        Assert.Throws<ArgumentNullException>("method", () => new CallerViewFingerprinter([]).Fingerprint(null!));
    }

    private static UInt128 View(params string?[] facts) => new CallerViewFingerprinter([.. facts.Select(static fact => new Fact(fact))]).Fingerprint(Method());

    private sealed class Fact(string? value) : ICalleeFactReader
    {
        public string? Read(MethodInstanceModel method) => value;
    }
}
