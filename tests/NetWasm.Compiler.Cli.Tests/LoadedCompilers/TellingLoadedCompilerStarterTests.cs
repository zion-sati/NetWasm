// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class TellingLoadedCompilerStarterTests : ILoadedCompilerStarter, IEndReasonTaker
{
    private static readonly NwcArguments Compile = NwcTestArguments.Read(CompileCliOptions.Names, ["App.dll"]);
    private readonly RecordingConsole _console = new();
    private EndReason? _reason;
    private (NwcArguments, string, string)? _started;

    [Theory]
    [InlineData(null, "it had no edit")]
    [InlineData("obj/told.txt", "it had no edit (more in obj/told.txt)")]
    public void TellsWhyTheLastOneEndedBeforeAnotherStarts(string? details, string said)
    {
        _reason = new("it had no edit", details);

        Start();

        Assert.Equal(["NetWasm: The compiler that stayed loaded for the next edit had ended: " + said], _console.Lines);
        Assert.Equal((Compile, "note", "server"), _started);
    }

    [Fact]
    public void SaysNothingWithoutAReason()
    {
        Start();

        Assert.Empty(_console.Lines);
        Assert.NotNull(_started);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("starter", () => new TellingLoadedCompilerStarter(null!, this, _console));
        Assert.Throws<ArgumentNullException>("reasons", () => new TellingLoadedCompilerStarter(this, null!, _console));
        Assert.Throws<ArgumentNullException>("console", () => new TellingLoadedCompilerStarter(this, this, null!));
    }

    void ILoadedCompilerStarter.Start(NwcArguments arguments, string notePath, string serverPath) => _started = (arguments, notePath, serverPath);

    EndReason? IEndReasonTaker.Take(string notePath)
    {
        Assert.Equal("note", notePath);
        Assert.Null(_started);
        return _reason;
    }

    private void Start() => new TellingLoadedCompilerStarter(this, this, _console).Start(Compile, "note", "server");
}
