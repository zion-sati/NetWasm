// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class CommandInvokerTests
{
    [Fact]
    public void InvokesToolAndPersistsItsOutput()
    {
        using var directory = new TemporaryDirectory();
        var command = new RuntimeCommand(
            NetWasm.TestInfrastructure.DotNetHost.Executable,
            ImmutableArray.Create("--version"),
            directory.PathTo("logs/tool.log"));

        var invoker = Assert.IsAssignableFrom<ICommandInvoker>(new CommandInvoker(new ToolOutputExcerptFormatter()));
        invoker.Invoke(command);

        Assert.NotEmpty(File.ReadAllText(command.LogPath));
    }

    // Binaryen reads its thread count from the environment. A count the user set stands.
    [Theory]
    [InlineData(null, 4, "threads=4.")]
    [InlineData(" ", 4, "threads=4.")]
    [InlineData("12", 4, "threads=12.")]
    [InlineData("12", null, "threads=12.")]
    public void LimitsBinaryensThreadsUnlessTheUserChoseThem(string? configured, int? maximum, string expected)
    {
        using var directory = new TemporaryDirectory();
        var command = new RuntimeCommand(
            OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh",
            OperatingSystem.IsWindows()
                ? ["/d", "/c", "echo", "threads=%BINARYEN_CORES%."]
                : ["-c", "echo threads=$BINARYEN_CORES."],
            directory.PathTo("logs/tool.log"))
        {
            MaximumThreads = maximum,
        };
        var previous = Environment.GetEnvironmentVariable("BINARYEN_CORES");
        Environment.SetEnvironmentVariable("BINARYEN_CORES", configured);
        try
        {
            new CommandInvoker(new ToolOutputExcerptFormatter()).Invoke(command);
        }
        finally
        {
            Environment.SetEnvironmentVariable("BINARYEN_CORES", previous);
        }

        Assert.Contains(expected, File.ReadAllText(command.LogPath), StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsToolFailureThroughLogPath()
    {
        using var directory = new TemporaryDirectory();
        var command = new RuntimeCommand(
            NetWasm.TestInfrastructure.DotNetHost.Executable,
            ImmutableArray.Create("--definitely-invalid-netwasm-option"),
            directory.PathTo("logs/tool.log"));

        var exception = Assert.Throws<RuntimeToolFailureException>(() => new CommandInvoker(new ToolOutputExcerptFormatter()).Invoke(command));

        Assert.Contains(Path.GetFullPath(command.LogPath), exception.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(command.LogPath));
        Assert.Contains($"('{Path.GetFileName(command.ExecutablePath)}') failed with exit code ", exception.Message,
            StringComparison.Ordinal);
    }

    // A failed tool's last lines are in the message, which is often all a build log keeps: the build's NWPACK001
    // error otherwise names only a log file a CI run does not keep.
    [Fact]
    public void ReportsToolFailureWithItsLastOutput()
    {
        using var directory = new TemporaryDirectory();
        var command = new RuntimeCommand(
            NetWasm.TestInfrastructure.DotNetHost.Executable,
            ImmutableArray.Create("--definitely-invalid-netwasm-option"),
            directory.PathTo("logs/tool.log"));

        var exception = Assert.Throws<RuntimeToolFailureException>(() => new CommandInvoker(new ToolOutputExcerptFormatter()).Invoke(command));

        var log = File.ReadAllText(command.LogPath).ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        Assert.NotEmpty(log[^1]);
        Assert.Contains(" Its last output:\n", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(log[^1], exception.Message, StringComparison.Ordinal);
    }

    // NWPACK001 shows only the message, so it names the tool and why it could not start (zion-sati/NetWasm#236).
    [Fact]
    public void ReportsToolStartFailureWithItsCause()
    {
        using var directory = new TemporaryDirectory();
        var command = new RuntimeCommand(
            directory.PathTo("missing-tool"),
            [],
            directory.PathTo("logs/tool.log"));

        var exception = Assert.Throws<InvalidOperationException>(() => new CommandInvoker(new ToolOutputExcerptFormatter()).Invoke(command));

        Assert.StartsWith($"A NetWasm runtime tool could not be executed ('{command.ExecutablePath}'): ", exception.Message,
            StringComparison.Ordinal);
        Assert.EndsWith(exception.InnerException!.Message, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsNullCommand() =>
        Assert.Throws<ArgumentNullException>(() => new CommandInvoker(new ToolOutputExcerptFormatter()).Invoke(null!));
}
