// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class ContributedStringReaderTests
{
    [Fact]
    public void AppendableLiteralsAreNoContribution()
    {
        var analysis = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001));
        analysis = analysis with { Instructions = analysis.Instructions with { Strings = ["a", "b"] } };

        Assert.Equal(["a", "b"], new ProgramStringReader().Read(analysis));
        Assert.Empty(new AppendableStringReader().Read(analysis));
        Assert.Throws<ArgumentNullException>("analysis", () => new ProgramStringReader().Read(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => new AppendableStringReader().Read(null!));
    }
}
