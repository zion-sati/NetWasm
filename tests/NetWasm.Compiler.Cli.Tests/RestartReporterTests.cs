// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class RestartReporterTests
{
    private readonly CompileCliCommandTests.LinesConsole _console = new();

    [Fact]
    public void ABuildThatRestartsNothingSaysNothing()
    {
        new RestartReporter(_console).Report(CliTestData.Compilation());

        Assert.Empty(_console.Lines);
    }

    [Fact]
    public void TheReasonIsGiven()
    {
        new RestartReporter(_console).Report(CliTestData.Compilation() with { RestartReason = "the room is full" });

        Assert.Equal(["NetWasm: Hot reload starts the app again: the room is full."], _console.Lines);
    }

    [Fact]
    public void NeedsItsConsoleAndACompilation()
    {
        Assert.Throws<ArgumentNullException>("console", () => new RestartReporter(null!));
        Assert.Throws<ArgumentNullException>("compilation", () => new RestartReporter(_console).Report(null!));
    }
}
