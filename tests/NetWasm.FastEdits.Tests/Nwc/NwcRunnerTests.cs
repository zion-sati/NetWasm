// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Nwc;

namespace NetWasm.FastEdits.Tests.Nwc;

// A program takes the place of nwc. Its first argument says what it does.
public sealed class NwcRunnerTests : IDisposable
{
    private static readonly string Runtime = System.IO.Path.TrimEndingDirectorySeparator(RuntimeEnvironment.GetRuntimeDirectory());
    private readonly TestFolder _folder = new();

    public NwcRunnerTests()
    {
        _folder.Write("nwc.cs", """
            using System; using System.IO; using System.Linq; using System.Threading;
            static class Nwc
            {
                static int Main(string[] arguments)
                {
                    File.WriteAllText("process", Environment.ProcessId.ToString());
                    switch (arguments[0])
                    {
                        case "fails": Console.Error.WriteLine("nwc: no such file"); return 3;
                        case "refuses": Console.Error.WriteLine("error: no such folder"); return 1;
                        case "refusesOnOutput": Console.WriteLine("error: no such folder"); return 1;
                        case "babbles": Console.WriteLine("hello"); break;
                        case "denies": Console.WriteLine("{\"Kind\":2,\"Lines\":[]}"); break;
                        case "hangs": Thread.Sleep(Timeout.Infinite); break;
                        case "talks": Console.Error.WriteLine(new string('x', 1 << 20)); goto default;
                        default: Console.WriteLine(File.ReadAllText("answer")); break;
                    }
                    var word = Console.ReadLine();
                    if (arguments[0] == "talks") { Console.Error.WriteLine(new string('x', 1 << 20)); Console.WriteLine(new string('x', 1 << 20)); Console.WriteLine(); Console.WriteLine("{\"Kind\":2}"); }
                    if (arguments[0] == "ends") Console.WriteLine("NetWasm: No compiler stays loaded for the next edit: no memory");
                    File.WriteAllText("word", word ?? "none");
                    File.WriteAllLines("arguments", arguments);
                    File.WriteAllLines("variables", Environment.GetEnvironmentVariables().Keys.Cast<string>());
                    return arguments[0] == "fills" ? 1 : word != "keep" || arguments[0] == "loses" ? 3 : 0;
                }
            }
            """);
        var (ok, output) = _folder.Compile(_folder.Arguments("/target:exe", "nwc.cs"));
        Assert.True(ok, output);
        _folder.Write("out/App.runtimeconfig.json", JsonSerializer.Serialize(new { runtimeOptions = new { framework = new { name = "Microsoft.NETCore.App", version = System.IO.Path.GetFileName(Runtime) } } }));
        _folder.Write("answer", JsonSerializer.Serialize(new(LoadedCompilerAnswerKind.Compiled) { Lines = ["warning \u00fc", "two"] }, LoadedCompilerJsonContext.Default.LoadedCompilerAnswer));
    }

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("answers")]
    [InlineData("talks")]
    public async Task AnEditIsKeptOnceItIsPlaced(string what)
    {
        var hadWord = true;

        var lines = await Run(what, () =>
        {
            hadWord = File.Exists(Path("word"));
            return Task.FromResult(true);
        });

        Assert.Equal(["warning \u00fc", "two"], lines!.Value[..2]);
        Assert.False(hadWord);
        Assert.Equal("keep", File.ReadAllText(Path("word")));
        Assert.Equal([what, "a b", "-loadpatch+", "-edit:0123"], File.ReadAllLines(Path("arguments")));
    }

    // Such as that no compiler stays loaded, which slows only the next edit down.
    [Fact]
    public async Task WhateverItSaysAfterTheAnswerIsShown()
    {
        Assert.Equal(["warning \u00fc", "two", "NetWasm: No compiler stays loaded for the next edit: no memory"], (await Run("ends", static () => Task.FromResult(true)))!.Value);
        Assert.Equal(["warning \u00fc", "two", new('x', 1 << 20), "{\"Kind\":2}"], (await Run("talks", static () => Task.FromResult(true)))!.Value);
    }

    // It has nothing to make up for then, whatever nwc ends with.
    [Theory]
    [InlineData("answers")]
    [InlineData("fills")]
    public async Task AnEditThatMayNotBeKeptIsDropped(string what)
    {
        Assert.Null(await Run(what, static () => Task.FromResult(false)));

        Assert.Equal("none", File.ReadAllText(Path("word")));
    }

    // This process has variables of dotnet watch, and nwc compares some of them with those of the build.
    [Fact]
    public async Task ItGetsTheVariablesOfTheBuildOnly()
    {
        await Run("answers", static () => Task.FromResult(true));

        Assert.NotNull(Environment.GetEnvironmentVariable("PATH"));
        // The system adds these by itself.
        Assert.Equal(["FROM_THE_BUILD"], File.ReadAllLines(Path("variables")).Except(["__CF_USER_TEXT_ENCODING", "SystemRoot"]));
    }

    [Theory]
    [InlineData("fails", "The compiler cannot add this edit to the running app. nwc: no such file")]
    // The folder of the edits is gone, or the lock in it is another user's.
    [InlineData("refuses", "nwc did not compile the edit (exit code 1). error: no such folder")]
    [InlineData("refusesOnOutput", "nwc answered an edit with 'error: no such folder'")]
    [InlineData("babbles", "nwc answered an edit with 'hello'")]
    [InlineData("denies", """nwc answered an edit with '{"Kind":2,"Lines":[]}'""")]
    public async Task WithoutAnAnswerABuildIsNeeded(string what, string reason)
    {
        var isAsked = false;

        var needed = await Assert.ThrowsAsync<BuildNeededException>(() => Run(what, () => Task.FromResult(isAsked = true)));

        Assert.Equal(reason, needed.Message);
        Assert.False(isAsked);
        AssertHasEnded();
    }

    // The page has the edit, and the kept compile may lack it.
    [Theory]
    [InlineData("loses", "The compiler cannot add this edit to the running app.")]
    // It could not write a file, as on a full disk.
    [InlineData("fills", "nwc did not compile the edit (exit code 1).")]
    public async Task AnEditThatNwcLostNeedsABuild(string what, string reason)
    {
        var needed = await Assert.ThrowsAsync<BuildNeededException>(() => Run(what, static () => Task.FromResult(true)));

        Assert.Equal(reason, needed.Message);
    }

    [Fact]
    public async Task ItEndsIfTheEditIsNotWantedAnyMore()
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = Run("hangs", static () => Task.FromResult(true), stopping.Token);
        while (!File.Exists(Path("process")) || File.ReadAllText(Path("process")).Length == 0) await Task.Delay(10, TestContext.Current.CancellationToken);

        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        AssertHasEnded();
    }

    [Fact]
    public async Task ItEndsIfTheEditCannotBePlaced()
    {
        await Assert.ThrowsAsync<IOException>(() => Run("answers", static () => throw new IOException()));

        AssertHasEnded();
        Assert.False(File.Exists(Path("word")) && File.ReadAllText(Path("word")) == "keep");
    }

    [Fact]
    public async Task ItNeedsAllItsArguments()
    {
        var command = new NwcCommand("nwc", [], "", ImmutableDictionary<string, string>.Empty);
        static Task<bool> Keep() => Task.FromResult(true);

        await Assert.ThrowsAsync<ArgumentNullException>("command", static () => new NwcRunner().RunAsync(null!, "e", Keep, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>("edit", () => new NwcRunner().RunAsync(command, "", Keep, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>("mayKeep", () => new NwcRunner().RunAsync(command, "e", null!, TestContext.Current.CancellationToken));
    }

    private string Path(string name) => System.IO.Path.Combine(_folder.Root, name);

    private Task<ImmutableArray<string>?> Run(string what, Func<Task<bool>> mayKeep, CancellationToken? cancellationToken = null) => new NwcRunner().RunAsync(
        new(System.IO.Path.GetFullPath(System.IO.Path.Combine(Runtime, "../../..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet")), [Path("out/App.dll"), what, "a b"], _folder.Root,
            ImmutableDictionary<string, string>.Empty.Add("FROM_THE_BUILD", "1")),
        // Without an end of its own the program waits for a word.
        "0123", mayKeep, cancellationToken ?? TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(60));

    private void AssertHasEnded() => Assert.Throws<ArgumentException>(() => Process.GetProcessById(int.Parse(File.ReadAllText(Path("process")), System.Globalization.CultureInfo.InvariantCulture)));
}
