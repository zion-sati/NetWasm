// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class InputVerdictTests
{
    private static readonly LoadedCompilerAnswer Answer = new(LoadedCompilerAnswerKind.Compiled) { Lines = ["one\ntwo", "\"three\""] };
    private readonly RecordingConsole _console = new();

    [Theory]
    [InlineData("keep\n", true)]
    [InlineData("keep", true)]
    [InlineData("drop\n", false)]
    [InlineData("keep it\n", false)]
    [InlineData("\nkeep\n", false)]
    [InlineData("", false)]
    public void OnlyItsWordKeepsTheEdit(string input, bool keeps)
    {
        Assert.Equal(keeps, new InputVerdict(_console, () => new StringReader(input), TimeSpan.FromMinutes(1)).Keeps(Answer));

        Assert.Equal(["{\"Kind\":1,\"Lines\":[\"one\\ntwo\",\"\\u0022three\\u0022\"]}"], _console.Lines);
    }

    [Fact]
    public void ASilenceDropsIt()
    {
        using var never = new ManualResetEventSlim();

        Assert.False(new InputVerdict(_console, () =>
        {
            never.Wait(TimeSpan.FromMinutes(1), CancellationToken.None);
            return new StringReader("keep");
        }, TimeSpan.FromMilliseconds(50)).Keeps(Answer));

        never.Set();
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("console", () => new InputVerdict(null!, () => TextReader.Null, default));
        Assert.Throws<ArgumentNullException>("input", () => new InputVerdict(_console, null!, default));
        Assert.Throws<ArgumentNullException>("answer", () => new InputVerdict(_console, () => TextReader.Null, default).Keeps(null!));
    }
}
