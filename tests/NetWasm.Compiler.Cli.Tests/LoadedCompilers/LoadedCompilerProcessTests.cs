// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// Real processes: what the loaded compiler of one project writes is what a new nwc writes for its twin.
public sealed class LoadedCompilerProcessTests
{
    // Each version of the program, and whether the loaded compiler serves the edit that leads to it.
    private static readonly (string Members, bool Served)[] Edits =
    [
        ("""public static int Run(int value) => Text(value).Length; private static string Text(int value) => "first" + value;""", false),
        ("""public static int Run(int value) => Text(value).Length; private static string Text(int value) => "second text" + value;""", true),
        ("""public static int Run(int value) => Text(value).Length + 3; private static string Text(int value) => "second text" + value;""", true),
        ("""public static int Run(int value) => Text(value).Length + Added(value); private static string Text(int value) => "second text" + value; private static int Added(int value) => value * 2;""", true),
        ("""public static int Run(int value) => Text(value).Length + Added(value); private static string Text(int value) => "third" + value; private static int Added(int value) => value * 5;""", true),
        ("""public static int Run(int value) => Text(value).Length + Added(value) + new Held(value).Twice; private static string Text(int value) => "third" + value; private static int Added(int value) => value * 5; private sealed class Held(int value) { public int Twice => value * 2; }""", false),
        ("""public static int Run(int value) => Text(value).Length + Added(value) + new Held(value).Twice; private static string Text(int value) => "fourth" + value; private static int Added(int value) => value * 5; private sealed class Held(int value) { public int Twice => value * 3; }""", true),
    ];

    // On Windows every handle that can be inherited goes to a new process, unless .NET 11 or later is told which ones may.
    public LoadedCompilerProcessTests() =>
        Assert.SkipWhen(OperatingSystem.IsWindows() && !WatchedProject.LimitsInheritedHandles, "The output of an nwc on .NET 10 stays open there while the loaded compiler runs.");

    // MSBuild waits for the end of its tool's output, which comes only when nobody holds it open any more.
    [Fact]
    public async Task TheOutputOfTheNwcThatStartsItEndsWithThatNwc()
    {
        using var assets = TestAssets.Create();
        using var watched = new WatchedProject(assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(assets, 0));

        using var process = watched.Start("", [.. watched.Arguments, .. WatchedProject.Loading]);
        await Task.WhenAll(process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken), process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken))
            .WaitAsync(TimeSpan.FromMinutes(3), TestContext.Current.CancellationToken);

        Assert.True(watched.Runs);
    }

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void WritesWhatANewNwcWrites(string platform)
    {
        using var assets = TestAssets.Create();
        using var watched = new WatchedProject(assets, platform, loads: true, "watched");
        using var plain = new WatchedProject(assets, platform, loads: false, "plain");
        RunningProcess? first = null;
        for (var version = 0; version < Edits.Length; version++)
        {
            var assembly = Compile(assets, version);
            watched.Edit(assembly);
            plain.Edit(assembly);
            if (watched.Loaded is { } loaded)
            {
                WatchedProject.Settle(loaded);
                var before = watched.Files();
                var answer = watched.Ask(loaded)!.Kind;
                Assert.Equal(Edits[version].Served ? LoadedCompilerAnswerKind.Compiled : LoadedCompilerAnswerKind.NotServed, answer);
                // What it leaves to the nwc that asked finds everything as it was.
                if (!Edits[version].Served) Assert.Equal(before, watched.Files());
            }
            if (!Edits[version].Served) watched.Build();
            plain.Build();

            Assert.Equal(plain.Outputs(), watched.Outputs());
            Assert.True(watched.Runs);
            WatchedProject.Settle(watched.Loaded!);
            WatchedProject.AssertSame(plain.Kept(), watched.Kept());
            first ??= watched.Loaded!.Process;
        }
        // One did it all: the edit it did not serve left it as it was.
        Assert.Equal(first, watched.Loaded!.Process);
        AssertNoOpenFiles(watched);

        // And through nwc, as a build does.
        watched.Edit(Compile(assets, 5));
        plain.Edit(Compile(assets, 5));
        watched.Build();
        plain.Build();
        Assert.Equal(plain.Outputs(), watched.Outputs());
    }

    // What an edit in a folder of its own gets there is what a build of it gets, and the project's own files stay the last
    // build's. The edit after it follows it, and so does a build.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompilesAnEditInAFolderOfItsOwn(bool loads)
    {
        using var assets = TestAssets.Create();
        using var edited = new WatchedProject(assets, "wasm32", loads, "edited");
        using var plain = new WatchedProject(assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { edited, plain })
        {
            project.Edit(CompileWithSymbols(assets, 0));
            project.Build();
        }
        var before = edited.Outputs();
        foreach (var version in new[] { 1, 2, 3, 4 })
        {
            var name = edited.EditAlone(CompileWithSymbols(assets, version));
            plain.Edit(CompileWithSymbols(assets, version));

            if (loads)
            {
                var loaded = edited.Loaded!;
                var answer = WatchedProject.Ask(loaded, edited.Request(loaded) with { WholeModule = false, Edit = name });
                Assert.Equal(LoadedCompilerAnswerKind.Compiled, answer!.Kind);
            }
            else
            {
                edited.Build("-loadpatch+", $"-edit:{name}");
            }
            plain.Build("-loadpatch+");

            var folder = edited.EditOutputs(name);
            Assert.True(folder.Remove("App.dll"));
            Assert.True(folder.Remove("App.pdb"));
            // Its stack traces name its own lines: the symbols of the last build lie beside that build's assembly.
            var line = $"App.cs:line {FirstLine(version) + 5}";
            Assert.Contains(line, Encoding.Unicode.GetString(File.ReadAllBytes(Path.Combine(edited.EditFolder(name), "app.wasm.method-symbols"))), StringComparison.Ordinal);
            Assert.DoesNotContain(line, Encoding.Unicode.GetString(File.ReadAllBytes(Path.Combine(edited.Folder, "bin", "app.wasm.method-symbols"))), StringComparison.Ordinal);
            Assert.Contains("app.wasm.patch.wasm", folder.Keys);
            Assert.Contains("app.wasm.load.wasm", folder.Keys);
            var expected = plain.Outputs();
            Assert.All(folder, file => Assert.Equal(expected[file.Key], file.Value));
            Assert.Equal(before, edited.Outputs());
        }

        edited.Edit(CompileWithSymbols(assets, 6));
        plain.Edit(CompileWithSymbols(assets, 6));
        edited.Build();
        plain.Build();
        Assert.Equal(plain.Outputs(), edited.Outputs());
    }

    [Fact]
    public void WhateverHappensToItABuildIsThere()
    {
        using var assets = TestAssets.Create();
        using var watched = new WatchedProject(assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(assets, 0));
        watched.Build();
        var first = watched.Loaded!;
        Assert.True(watched.Runs);

        // It is killed: the next build compiles, and starts another.
        new ProcessEnder(new RunningProcessReader()).End(first.Process);
        watched.Edit(Compile(assets, 1));
        watched.Build();
        var second = watched.Loaded!;
        Assert.NotEqual(first, second);
        Assert.True(watched.Runs);

        // Another option: it ends, and one for that option takes its place.
        watched.Build("-typenames:Full");
        Assert.NotEqual(second, watched.Loaded);
        Assert.True(watched.Runs);
        Assert.False(WatchedProject.IsRunning(second.Process));

        // Its file names somebody else's process: that one goes on.
        var third = watched.Loaded!;
        var own = new RunningProcessReader().Read(Environment.ProcessId)!;
        File.WriteAllText(watched.NotePath,
            JsonSerializer.Serialize(third with { Process = own with { Program = "/bin/other" } }, LoadedCompilerJsonContext.Default.LoadedCompilerNote));
        watched.Build("-typenames:Full");
        Assert.True(watched.Runs);
        Assert.NotEqual(third.Name, watched.Loaded!.Name);
        // The one that the file named before is not named any more, and ends too.
        Assert.True(WatchedProject.Exits.Wait(third.Process, TimeSpan.FromSeconds(60)));
        Assert.True(watched.Runs);
    }

    // Each has a compiler of its own, and neither gets the other's program.
    [Fact]
    public async Task TwoProjectsBuildAtTheSameTime()
    {
        using var assets = TestAssets.Create();
        using var one = new WatchedProject(assets, "wasm32", loads: true, "one");
        using var two = new WatchedProject(assets, "wasm32", loads: true, "two");
        using var plainOne = new WatchedProject(assets, "wasm32", loads: false, "plain-one");
        using var plainTwo = new WatchedProject(assets, "wasm32", loads: false, "plain-two");
        (WatchedProject Project, int First, int Next)[] projects = [(one, 0, 1), (two, 3, 4), (plainOne, 0, 1), (plainTwo, 3, 4)];
        foreach (var (project, first, _) in projects) project.Edit(Compile(assets, first));

        await Task.WhenAll(projects.Select(static project => Task.Run(() => project.Project.Build())));
        Assert.NotEqual(one.Loaded!.Process, two.Loaded!.Process);

        foreach (var (project, _, next) in projects) project.Edit(Compile(assets, next));
        var answers = await Task.WhenAll(Task.Run(() => one.Ask(one.Loaded!)), Task.Run(() => two.Ask(two.Loaded!)));
        plainOne.Build();
        plainTwo.Build();

        Assert.All(answers, static answer => Assert.Equal(LoadedCompilerAnswerKind.Compiled, answer!.Kind));
        Assert.Equal(plainOne.Outputs(), one.Outputs());
        Assert.Equal(plainTwo.Outputs(), two.Outputs());
        Assert.NotEqual(one.Outputs(), two.Outputs());
    }

    // `dotnet watch` ends a build when the next edit comes. The nwc that asked is gone then, wherever it was.
    [Theory]
    [InlineData(6)]
    [InlineData(int.MaxValue)]
    public void AClientThatDiesLeavesTheNextOneABuild(int sent)
    {
        using var assets = TestAssets.Create();
        using var watched = new WatchedProject(assets, "wasm32", loads: true, "watched");
        using var plain = new WatchedProject(assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { watched, plain }) project.Edit(Compile(assets, 0));
        watched.Build();
        plain.Build();
        var loaded = watched.Loaded!;

        watched.Edit(Compile(assets, 1));
        using var message = new MemoryStream();
        new MessageWriter().Write(message, JsonSerializer.SerializeToUtf8Bytes(watched.Request(loaded), LoadedCompilerJsonContext.Default.LoadedCompilerRequest), TimeSpan.FromSeconds(5));
        using (var client = new PipeConnector().Connect(loaded.Name, TimeSpan.FromSeconds(30))!)
        {
            client.Write(message.ToArray().AsSpan(0, Math.Min(sent, (int)message.Length)));
        }

        // Whether or not the edit was compiled for the client that is gone, the next build has it, and so has the one after.
        plain.Edit(Compile(assets, 1));
        Assert.Equal(LoadedCompilerAnswerKind.Compiled, watched.Ask(loaded)!.Kind);
        plain.Build();
        foreach (var project in new[] { watched, plain }) project.Edit(Compile(assets, 2));
        Assert.Equal(LoadedCompilerAnswerKind.Compiled, watched.Ask(loaded)!.Kind);
        plain.Build();
        Assert.Equal(plain.Outputs(), watched.Outputs());
        Assert.Equal(loaded, watched.Loaded);
    }

    // A file somebody damaged: no path is made of what it holds.
    [Theory]
    [InlineData("""{"Name":"../kept","Process":{"Id":1,"Started":"2026-12-27T00:00:00Z","Program":"/tools/nwc"}}""")]
    [InlineData("""{"Name":"0123456789abcdef01""")]
    [InlineData("\0\u0001")]
    public void ADamagedFileIsReplaced(string content)
    {
        using var assets = TestAssets.Create();
        using var watched = new WatchedProject(assets, "wasm32", loads: true, "watched");
        // A file of this test alone, where the name would lead.
        var name = "kept-" + Guid.NewGuid().ToString("N");
        var kept = Path.Combine(Path.GetTempPath(), name);
        File.WriteAllText(kept, "");
        File.WriteAllText(watched.NotePath, content.Replace("kept", name, StringComparison.Ordinal));
        watched.Edit(Compile(assets, 0));

        watched.Build();

        Assert.True(watched.Runs);
        Assert.True(File.Exists(kept));
        File.Delete(kept);
    }

    // `dotnet clean`, or somebody deleted obj, after a build asked and before the files are written.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NothingComesBackOnceTheProjectIsCleaned(bool all)
    {
        using var assets = TestAssets.Create();
        using var watched = new WatchedProject(assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(assets, 0));
        watched.Build();
        var loaded = watched.Loaded!;
        watched.Edit(Compile(assets, 1));

        File.Delete(watched.NotePath);
        if (all) Directory.Delete(Path.Combine(watched.Folder, "obj"), recursive: true);
        var before = watched.Files();

        Assert.Null(watched.Ask(loaded));
        Assert.True(WatchedProject.Exits.Wait(loaded.Process, TimeSpan.FromSeconds(60)));
        Assert.Equal(before, watched.Files());
        Assert.Equal(!all, Directory.Exists(Path.Combine(watched.Folder, "obj")));
    }

    // The nwc that started it was ended before it wrote the file.
    [Fact]
    public void OneThatNoFileNamesEnds()
    {
        using var assets = TestAssets.Create();
        using var watched = new WatchedProject(assets, "wasm32", loads: true, "watched");
        var start = new LoadedCompilerStart(Guid.NewGuid().ToString("N"), "obj/loaded-compiler.json", "server.json", ["obj/App.dll", "-out:bin/app.wasm"]);

        using var process = watched.Start(JsonSerializer.Serialize(start, LoadedCompilerStartJsonContext.Default.LoadedCompilerStart), "stay", "-nologo");

        Assert.True(process.WaitForExit(60_000));
        Assert.Equal(0, process.ExitCode);
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + start.Name)));
        Assert.Equal(["server.json"], Directory.GetFiles(watched.Folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName));
    }

    // On Windows an open file could not be written or deleted. Linux tells which ones a process has open.
    private static void AssertNoOpenFiles(WatchedProject project)
    {
        if (!OperatingSystem.IsLinux()) return;
        var open = Directory.EnumerateFileSystemEntries($"/proc/{project.Loaded!.Process.Id}/fd").Select(static path => new FileInfo(path).LinkTarget).OfType<string>();
        Assert.DoesNotContain(open, path => path.StartsWith(Path.GetDirectoryName(project.Folder)!, StringComparison.Ordinal));
    }

    private static string Compile(TestAssets assets, int version) => assets.CompileSource("App", Source(version));

    // The code of each version is on another line, so that symbols of another version show.
    private static string CompileWithSymbols(TestAssets assets, int version) => assets.CompileSourceWithPortablePdb("App", new string('\n', FirstLine(version)) + Source(version));

    private static int FirstLine(int version) => 100 * (version + 1);

    private static string Source(int version) => $$"""
        namespace Watched;
        public static class Program
        {
            [System.Runtime.InteropServices.JavaScript.JSExport("run")]
            {{Edits[version].Members}}
        }
        """;
}
