// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// Real processes: what the loaded compiler of one project writes is what a new nwc writes for its twin.
public sealed class LoadedCompilerProcessTests : IDisposable
{
    // Each version of the program, and whether the loaded compiler serves the edit that leads to it.
    private static readonly (string Members, bool Served)[] Edits =
    [
        ("""public static int Run(int value) => Text(value).Length; private static string Text(int value) => "first" + value;""", false),
        ("""public static int Run(int value) => Text(value).Length; private static string Text(int value) => "second text" + value;""", true),
        ("""public static int Run(int value) => Text(value).Length + 3; private static string Text(int value) => "second text" + value;""", true),
        ("""public static int Run(int value) => Text(value).Length + Added(value); private static string Text(int value) => "second text" + value; private static int Added(int value) => value * 2;""", true),
        ("""public static int Run(int value) => Text(value).Length + Added(value); private static string Text(int value) => "third" + value; private static int Added(int value) => value * 5;""", true),
        ("""public static int Run(int value) => Text(value).Length + Added(value) + (((object)new Held(value)).Equals(value) ? 1 : new Held(value).Twice); private static string Text(int value) => "third" + value; private static int Added(int value) => value * 5; private struct Held(int value) { public int Twice => value * 2; }""", false),
        ("""public static int Run(int value) => Text(value).Length + Added(value) + (((object)new Held(value)).Equals(value) ? 1 : new Held(value).Twice); private static string Text(int value) => "fourth" + value; private static int Added(int value) => value * 5; private struct Held(int value) { public int Twice => value * 3; }""", true),
        ("""public static int Run(int value) => Text(value).Length + Added(value) + (((object)new Held(value)).Equals(value) ? 1 : new Held(value).Twice) + new Plain(value).Next; private static string Text(int value) => "fourth" + value; private static int Added(int value) => value * 5; private struct Held(int value) { public int Twice => value * 3; } private sealed class Plain(int value) { public int Next => value + 1; }""", true),
    ];
    // Its own clean-up comes after the test, so that an error there does not take the place of the test's.
    private readonly TestAssets _assets;

    // On Windows every handle that can be inherited goes to a new process, unless .NET 11 or later is told which ones may.
    public LoadedCompilerProcessTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && !WatchedProject.LimitsInheritedHandles, "The output of an nwc on .NET 10 stays open there while the loaded compiler runs.");
        _assets = TestAssets.Create();
    }

    // MSBuild waits for the end of its tool's output, which comes only when nobody holds it open any more.
    [Fact]
    public async Task TheOutputOfTheNwcThatStartsItEndsWithThatNwc()
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(0));

        using var process = watched.Start("", [.. watched.Arguments, .. WatchedProject.Loading]);
        await Task.WhenAll(process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken), process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken))
            .WaitAsync(TimeSpan.FromMinutes(3), TestContext.Current.CancellationToken);

        Assert.True(watched.Runs, watched.Missing);
    }

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void WritesWhatANewNwcWrites(string platform)
    {
        using var watched = new WatchedProject(_assets, platform, loads: true, "watched");
        using var plain = new WatchedProject(_assets, platform, loads: false, "plain");
        RunningProcess? first = null;
        for (var version = 0; version < Edits.Length; version++)
        {
            var assembly = Compile(version);
            watched.Edit(assembly);
            plain.Edit(assembly);
            if (watched.Loaded is { } loaded)
            {
                WatchedProject.Settle(loaded);
                var before = watched.Files();
                var answer = watched.Ask(loaded);
                WatchedProject.AssertAnswer(Edits[version].Served ? LoadedCompilerAnswerKind.Compiled : LoadedCompilerAnswerKind.NotServed, answer);
                // What it leaves to the nwc that asked finds everything as it was.
                if (!Edits[version].Served) WatchedProject.AssertSame(before, watched.Files());
            }
            if (!Edits[version].Served) watched.Build();
            plain.Build();

            Assert.Equal(plain.Outputs(), watched.Outputs());
            Assert.True(watched.Runs, watched.Missing);
            WatchedProject.Settle(watched.Needed);
            WatchedProject.AssertSame(plain.Kept(), watched.Kept());
            first ??= watched.Needed.Process;
        }
        // One did it all: the edit it did not serve left it as it was.
        Assert.Equal(first, watched.Needed.Process);
        AssertNoOpenFiles(watched);

        // And through nwc, as a build does.
        var last = _assets.CompileSource("App", Source(Edits.Length - 1).Replace("fourth", "fifth", StringComparison.Ordinal));
        watched.Edit(last);
        plain.Edit(last);
        watched.Build();
        plain.Build();
        Assert.Equal(plain.Outputs(), watched.Outputs());

        // A class that an edit takes away is read from the assembly before the edit, which only the one that stays has.
        watched.Edit(Compile(6));
        plain.Edit(Compile(6));
        watched.Build();
        plain.Build();
        Assert.Contains(watched.Outputs().Keys, static name => name.EndsWith(".patch.wasm", StringComparison.Ordinal));
        Assert.DoesNotContain(plain.Outputs().Keys, static name => name.EndsWith(".patch.wasm", StringComparison.Ordinal));
        Assert.True(watched.Runs, watched.Missing);
    }

    // What an edit in a folder of its own gets there is what a build of it gets, and the project's own files stay the last
    // build's. The edit after it follows it, and so does a build.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompilesAnEditInAFolderOfItsOwn(bool loads)
    {
        using var edited = new WatchedProject(_assets, "wasm32", loads, "edited");
        using var plain = new WatchedProject(_assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { edited, plain })
        {
            project.Edit(CompileWithSymbols(_assets, 0));
            project.Build();
        }
        var before = edited.Outputs();
        foreach (var version in new[] { 1, 2, 3, 4 })
        {
            var name = edited.EditAlone(CompileWithSymbols(_assets, version));
            plain.Edit(CompileWithSymbols(_assets, version));
            // Nothing asks for the assembly of the last build, or for its symbols.
            if (version == 4) foreach (var file in new[] { "App.dll", "App.pdb" }) File.Delete(Path.Combine(edited.Folder, "obj", file));

            if (loads)
            {
                var loaded = edited.Needed;
                var answer = WatchedProject.Ask(loaded, edited.Request(loaded) with { WholeModule = false, Edit = name });
                WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, answer);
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
            // A build has no such file.
            Assert.True(folder.Remove("app.wasm.names.json"));
            AssertNamesItsFiles(edited.EditFolder(name));
            var expected = plain.Outputs();
            Assert.All(folder, file => Assert.Equal(expected[file.Key], file.Value));
            Assert.Equal(before, edited.Outputs());
        }

        edited.Edit(CompileWithSymbols(_assets, 6));
        plain.Edit(CompileWithSymbols(_assets, 6));
        edited.Build();
        plain.Build();
        Assert.Equal(plain.Outputs(), edited.Outputs());
    }

    // A page reads the names from where the last build left them, and a large program has 100 MB.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEditWritesItsNamesOnlyIfTheyAreNotInPlace(bool loads)
    {
        using var edited = new WatchedProject(_assets, "wasm32", loads, "edited");
        edited.Edit(CompileWithSymbols(_assets, 0));
        edited.Build();

        // Another number on the same lines.
        Assert.Equal([], Names(EditLines(1, 0)));
        // The code moves, and nobody brings the new names to the page.
        Assert.Equal(["app.wasm.method-symbols", "app.wasm.type-symbols"], Names(EditLines(1, 1)));
        // The last compile had the same, but they are not in place.
        Assert.Equal(["app.wasm.method-symbols", "app.wasm.type-symbols"], Names(EditLines(2, 1)));

        string EditLines(int version, int lines)
        {
            var name = edited.EditAlone(_assets.CompileSourceWithPortablePdb("App", new string('\n', FirstLine(lines)) + Source(version)));
            if (!loads)
            {
                edited.Build("-loadpatch+", $"-edit:{name}");
                return name;
            }
            var loaded = edited.Needed;
            WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, WatchedProject.Ask(loaded, edited.Request(loaded) with { WholeModule = false, Edit = name }));
            return name;
        }

        IEnumerable<string> Names(string name)
        {
            AssertNamesItsFiles(edited.EditFolder(name));
            return edited.EditOutputs(name).Keys.Where(static file => file.EndsWith("-symbols", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
        }
    }

    // An edit whose nwc does not hear "keep" never was: not on the disk, and not for the next edit or build.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEditIsKeptOnlyOnItsWord(bool isLoaded)
    {
        using var edited = new WatchedProject(_assets, "wasm32", loads: true, "edited");
        using var plain = new WatchedProject(_assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { edited, plain })
        {
            project.Edit(Compile(0));
            project.Build();
        }
        var outputs = edited.Outputs();
        var last = "bin";
        foreach (var (version, word) in new[] { (1, "drop"), (2, null), (3, "keep"), (4, null), (4, "drop"), (4, "keep") })
        {
            if (!isLoaded && edited.Loaded is { } loaded) new ProcessEnder(RunningProcesses.Reader).End(loaded.Process);
            var name = edited.EditAlone(Compile(version));
            var before = plain.Kept();

            var (exitCode, answer) = edited.CompileEdit(name, word);

            // Told once another one starts, and only then.
            Assert.Equal(!isLoaded && word == "keep" ? $"NetWasm: The compiler that stayed loaded for the next edit had ended: {LostCompilerNoticer.Reason}{Environment.NewLine}" : "", edited.Said);
            Assert.StartsWith("{\"Kind\":1,", answer, StringComparison.Ordinal);
            Assert.Equal(outputs, edited.Outputs());
            if (edited.Runs) WatchedProject.Settle(edited.Needed);
            if (word != "keep")
            {
                Assert.Equal(EditExitCodes.NotKept, exitCode);
                WatchedProject.AssertSame(before, edited.Kept(last));
                continue;
            }
            Assert.Equal(0, exitCode);
            Assert.True(edited.Runs, edited.Missing);
            plain.Edit(Compile(version));
            plain.Build("-loadpatch+");
            last = Path.Combine("obj", "edits", name);
            WatchedProject.AssertSame(plain.Kept(), edited.Kept(last));
            var expected = plain.Outputs();
            var folder = edited.EditOutputs(name);
            Assert.True(folder.Remove("App.dll"));
            Assert.True(folder.Remove("app.wasm.names.json"));
            AssertNamesItsFiles(edited.EditFolder(name));
            Assert.All(folder, file => Assert.Equal(expected[file.Key], file.Value));
        }

        // An edit that it does not serve is left to a build, whatever the word.
        Assert.Equal((EditExitCodes.NotKept, null), edited.CompileEdit(edited.EditAlone(Compile(5)), "keep"));
        Assert.Equal("", edited.Said);
        WatchedProject.AssertSame(plain.Kept(), edited.Kept(last));

        edited.Edit(Compile(5));
        plain.Edit(Compile(5));
        edited.Build();
        plain.Build();
        Assert.Equal(plain.Outputs(), edited.Outputs());
    }

    // The page has no module yet that an edit could follow.
    [Fact]
    public void AnEditIsNeverAFullCompile()
    {
        using var edited = new WatchedProject(_assets, "wasm32", loads: true, "edited");
        var name = edited.EditAlone(Compile(0));

        Assert.Equal((EditExitCodes.NotKept, null), edited.CompileEdit(name, "keep"));

        Assert.False(edited.Runs);
        Assert.Equal(["App.dll"], Directory.EnumerateFiles(edited.EditFolder(name)).Select(Path.GetFileName));
    }

    // As after another save, which gives this one up and deletes its folder.
    [Fact]
    public void AnEditWhoseFilesAreGoneOrCutShortLeavesTheNextOneToTheSameCompiler()
    {
        using var edited = new WatchedProject(_assets, "wasm32", loads: true, "edited");
        edited.Edit(Compile(0));
        edited.Build();
        var loaded = edited.Needed;
        var gone = edited.EditAlone(Compile(1));
        Directory.Delete(edited.EditFolder(gone), recursive: true);
        var cut = edited.EditAlone(Compile(1));
        using (var assembly = File.OpenWrite(Path.Combine(edited.EditFolder(cut), "App.dll"))) assembly.SetLength(assembly.Length / 4);

        foreach (var name in new[] { gone, cut }) WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.NotServed, Ask(name));
        WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, Ask(edited.EditAlone(Compile(2))));

        Assert.True(edited.Runs, edited.Missing);
        Assert.Equal(loaded, edited.Needed);

        LoadedCompilerAnswer? Ask(string name) => WatchedProject.Ask(loaded, edited.Request(loaded) with { WholeModule = false, Edit = name });
    }

    [Fact]
    public void WhateverHappensToItABuildIsThere()
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(0));
        watched.Build();
        var first = watched.Needed;
        Assert.True(watched.Runs, watched.Missing);

        Assert.DoesNotContain("had ended", watched.Said, StringComparison.Ordinal);

        // It is killed: the next build compiles, says that it was gone, and starts another.
        new ProcessEnder(RunningProcesses.Reader).End(first.Process);
        watched.Edit(Compile(1));
        watched.Build();
        var second = watched.Needed;
        Assert.NotEqual(first, second);
        Assert.True(watched.Runs, watched.Missing);
        Assert.Contains("NetWasm: The compiler that stayed loaded for the next edit had ended: " + LostCompilerNoticer.Reason, watched.Said, StringComparison.Ordinal);

        // Another option: it ends, and one for that option takes its place.
        watched.Build("-typenames:Full");
        Assert.NotEqual(second, watched.Loaded);
        Assert.True(watched.Runs, watched.Missing);
        Assert.DoesNotContain("had ended", watched.Said, StringComparison.Ordinal);
        Assert.False(WatchedProject.IsRunning(second.Process));

        // Its file names somebody else's process: that one goes on.
        var third = watched.Needed;
        var own = RunningProcesses.Reader.Read(Environment.ProcessId)!;
        File.WriteAllText(watched.NotePath,
            JsonSerializer.Serialize(third with { Process = own with { Program = "/bin/other" } }, LoadedCompilerJsonContext.Default.LoadedCompilerNote));
        watched.Build("-typenames:Full");
        Assert.True(watched.Runs, watched.Missing);
        Assert.NotEqual(third.Name, watched.Needed.Name);
        // The one that the file named before is not named any more, and ends too.
        Assert.True(RunningProcesses.Exits.Wait(third.Process, TimeSpan.FromSeconds(60)));
        Assert.True(watched.Runs, watched.Missing);
    }

    // Each has a compiler of its own, and neither gets the other's program.
    [Fact]
    public async Task TwoProjectsBuildAtTheSameTime()
    {
        using var one = new WatchedProject(_assets, "wasm32", loads: true, "one");
        using var two = new WatchedProject(_assets, "wasm32", loads: true, "two");
        using var plainOne = new WatchedProject(_assets, "wasm32", loads: false, "plain-one");
        using var plainTwo = new WatchedProject(_assets, "wasm32", loads: false, "plain-two");
        (WatchedProject Project, int First, int Next)[] projects = [(one, 0, 1), (two, 3, 4), (plainOne, 0, 1), (plainTwo, 3, 4)];
        foreach (var (project, first, _) in projects) project.Edit(Compile(first));

        await Task.WhenAll(projects.Select(static project => Task.Run(() => project.Project.Build())));
        Assert.NotEqual(one.Needed.Process, two.Needed.Process);

        foreach (var (project, _, next) in projects) project.Edit(Compile(next));
        var answers = await Task.WhenAll(Task.Run(() => one.Ask(one.Needed)), Task.Run(() => two.Ask(two.Needed)));
        plainOne.Build();
        plainTwo.Build();

        Assert.All(answers, static answer => WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, answer));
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
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        using var plain = new WatchedProject(_assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { watched, plain }) project.Edit(Compile(0));
        watched.Build();
        plain.Build();
        var loaded = watched.Needed;

        watched.Edit(Compile(1));
        using var message = new MemoryStream();
        new MessageWriter().Write(message, JsonSerializer.SerializeToUtf8Bytes(watched.Request(loaded), LoadedCompilerJsonContext.Default.LoadedCompilerRequest), TimeSpan.FromSeconds(5));
        using (var client = new PipeConnector().Connect(loaded.Name, TimeSpan.FromSeconds(30))!)
        {
            client.Write(message.ToArray().AsSpan(0, Math.Min(sent, (int)message.Length)));
        }

        // Whether or not the edit was compiled for the client that is gone, the next build has it, and so has the one after.
        plain.Edit(Compile(1));
        WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, watched.Ask(loaded));
        plain.Build();
        foreach (var project in new[] { watched, plain }) project.Edit(Compile(2));
        WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, watched.Ask(loaded));
        plain.Build();
        Assert.Equal(plain.Outputs(), watched.Outputs());
        Assert.Equal(loaded, watched.Loaded);
    }

    // The page may have an edit whose confirmation got lost. A patch that starts from that edit's build would be made of what the
    // loaded compiler has dropped, so it starts from the build before. The page does not have that one, and loads again.
    [Fact]
    public void ThePatchAfterAnUnconfirmedAnswerStartsFromTheBuildBefore()
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        using var plain = new WatchedProject(_assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { watched, plain })
        {
            project.Edit(Compile(0));
            project.Build();
        }
        var (loaded, before) = (watched.Needed, watched.Identity("build"));

        watched.Edit(Compile(1));
        AskWithoutConfirming(watched, loaded);
        Assert.Equal(before, watched.Identity("from"));
        var unconfirmed = watched.Identity("build");

        foreach (var project in new[] { watched, plain }) project.Edit(Compile(2));
        WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, watched.Ask(loaded));
        plain.Build();
        Assert.NotEqual(before, unconfirmed);
        Assert.Equal(before, watched.Identity("from"));
        Assert.Equal(plain.Outputs(), watched.Outputs());
    }

    // For the loaded compiler nothing changed then, but the page may have the edit.
    [Fact]
    public void AnUnconfirmedEditThatIsUndoneIsNotTheLastBuild()
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(0));
        watched.Build();
        var (loaded, module) = (watched.Needed, watched.Outputs()["app.wasm"]);
        watched.Edit(Compile(1));
        AskWithoutConfirming(watched, loaded);
        var unconfirmed = watched.Identity("build");

        watched.Edit(Compile(0));
        WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Compiled, watched.Ask(loaded));

        Assert.NotEqual(unconfirmed, watched.Identity("build"));
        Assert.NotEqual(unconfirmed, watched.Identity("from"));
        Assert.Equal(module, watched.Outputs()["app.wasm"]);
    }

    // A file somebody damaged: no path is made of what it holds.
    [Theory]
    [InlineData("""{"Name":"../kept","Process":{"Id":1,"Started":"2026-12-27T00:00:00Z","Program":"/tools/nwc"}}""")]
    [InlineData("""{"Name":"0123456789abcdef01""")]
    [InlineData("\0\u0001")]
    public void ADamagedFileIsReplaced(string content)
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        // A file of this test alone, where the name would lead.
        var name = "kept-" + Guid.NewGuid().ToString("N");
        var kept = Path.Combine(Path.GetTempPath(), name);
        File.WriteAllText(kept, "");
        File.WriteAllText(watched.NotePath, content.Replace("kept", name, StringComparison.Ordinal));
        watched.Edit(Compile(0));

        watched.Build();

        Assert.True(watched.Runs, watched.Missing);
        Assert.True(File.Exists(kept));
        File.Delete(kept);
    }

    // `dotnet clean`, or somebody deleted obj, after a build asked and before the files are written.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NothingComesBackOnceTheProjectIsCleaned(bool all)
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(0));
        watched.Build();
        var loaded = watched.Needed;
        watched.Edit(Compile(1));

        File.Delete(watched.NotePath);
        if (all) Directory.Delete(Path.Combine(watched.Folder, "obj"), recursive: true);
        var before = watched.Files();

        // It took the request, so the nwc that asked knows that it was not alone, and does not compile itself.
        WatchedProject.AssertAnswer(LoadedCompilerAnswerKind.Accepted, watched.Ask(loaded));
        Assert.True(RunningProcesses.Exits.Wait(loaded.Process, TimeSpan.FromSeconds(60)));
        Assert.Equal(before, watched.Files());
        Assert.Equal(!all, Directory.Exists(Path.Combine(watched.Folder, "obj")));
    }

    // A clean between two builds. The loaded compiler still runs for a moment, and the build does not ask it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABuildRightAfterACleanCompilesItself(bool all)
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        using var plain = new WatchedProject(_assets, "wasm32", loads: false, "plain");
        watched.Edit(Compile(0));
        watched.Build();
        var loaded = watched.Needed;
        WatchedProject.Settle(loaded);

        File.Delete(watched.NotePath);
        Directory.Delete(Path.Combine(watched.Folder, "bin"), recursive: true);
        Directory.Delete(Path.Combine(watched.Folder, "obj", "units"), recursive: true);
        if (all) Directory.Delete(Path.Combine(watched.Folder, "obj"), recursive: true);
        Directory.CreateDirectory(Path.Combine(watched.Folder, "obj", "units"));
        Directory.CreateDirectory(Path.Combine(watched.Folder, "bin"));
        foreach (var project in new[] { watched, plain })
        {
            project.Edit(Compile(1));
            project.Build();
        }

        Assert.Equal(plain.Outputs(), watched.Outputs());
        Assert.NotEqual(loaded, watched.Needed);
        Assert.True(RunningProcesses.Exits.Wait(loaded.Process, TimeSpan.FromSeconds(60)));
        // It wrote nothing more, and left the file of the next one.
        Assert.Equal(plain.Outputs(), watched.Outputs());
        Assert.True(watched.Runs, watched.Missing);
    }

    // Another build ends it in the middle of a compile. The nwc that waits for the answer must not take it for one that failed, and
    // compile beside that build. The assembly is a pipe here that nobody writes to, so the compile does not get on.
    // Only for Linux, where the open files of a process tell that it has come that far.
    [Fact]
    public void AnNwcWhoseLoadedCompilerIsEndedByAnotherBuildWritesNothing()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Its open files are read there.");
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(0));
        watched.Build();
        var loaded = watched.Needed;
        WatchedProject.Settle(loaded);
        var assembly = Path.Combine(watched.Folder, "obj", "App.dll");
        File.Delete(assembly);
        var before = watched.Files().Where(static file => Path.GetFileName(file.Key) != "loaded-compiler.json").ToDictionary();
        using (var made = Process.Start("mkfifo", [assembly])) made.WaitForExit();
        string output;
        using (new FileStream(assembly, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            using var asking = watched.Start("", [.. watched.Arguments, .. WatchedProject.Loading]);
            Assert.True(SpinWait.SpinUntil(() => Reads(loaded.Process.Id, assembly), TimeSpan.FromMinutes(1)));
            // Whatever the build has left to do after the kill comes too late for it.
            var ender = new Killer(() => SpinWait.SpinUntil(() => asking.HasExited || Reads(asking.Id, assembly), TimeSpan.FromSeconds(30)));

            Assert.Null(RunningProcesses.EnderWith(ender).End(watched.NotePath, static _ => { }));

            Assert.True(ender.HasDecided);
            // One that compiles itself reads the pipe now, and waits too.
            var ended = asking.WaitForExit(2_000);
            if (!ended) asking.Kill();
            output = asking.StandardOutput.ReadToEnd() + asking.StandardError.ReadToEnd();
            Assert.True(ended, "It compiles by itself. " + output);
            Assert.Equal(1, asking.ExitCode);
        }
        File.Delete(assembly);

        Assert.Contains("another build of this project took over", output, StringComparison.Ordinal);
        Assert.Equal(before, watched.Files());
    }

    // It connected while the one before was served, so it never had a word, and the build that ended the loaded compiler compiles too.
    [Fact]
    public void AnNwcThatWasStillWaitingAndTheBuildThatEndedItsLoadedCompilerCompileOneAfterTheOther()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Its open files are read there.");
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        using var plain = new WatchedProject(_assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { watched, plain })
        {
            project.Edit(Compile(0));
            project.Build();
        }
        WatchedProject.Settle(watched.Needed);
        var loaded = watched.Needed;
        var assembly = Path.Combine(watched.Folder, "obj", "App.dll");
        File.Delete(assembly);
        using (var made = Process.Start("mkfifo", [assembly])) made.WaitForExit();
        var held = new FileStream(assembly, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, bufferSize: 0);
        using var served = watched.Start("", [.. watched.Arguments, .. WatchedProject.Loading]);
        Assert.True(SpinWait.SpinUntil(() => Reads(loaded.Process.Id, assembly), TimeSpan.FromMinutes(1)));
        using var waiting = watched.Start("", [.. watched.Arguments, .. WatchedProject.Loading]);
        Assert.True(SpinWait.SpinUntil(() => Clients(loaded) == 2, TimeSpan.FromMinutes(1)));

        Assert.Null(RunningProcesses.EnderWith(new ProcessEnder(RunningProcesses.Reader)).End(watched.NotePath, static _ => { }));
        using var build = watched.Start("", [.. watched.Arguments, "-loadedcompilerended:obj/loaded-compiler.json"]);

        // Whichever is the first stands still in the middle of its compile.
        Assert.True(SpinWait.SpinUntil(() => Reads(waiting.Id, assembly) || Reads(build.Id, assembly), TimeSpan.FromMinutes(1)));
        Assert.False(SpinWait.SpinUntil(() => Reads(waiting.Id, assembly) && Reads(build.Id, assembly), TimeSpan.FromSeconds(4)), "Both compile at once.");
        File.Delete(assembly);
        foreach (var project in new[] { watched, plain }) project.Edit(Compile(1));
        held.Write(File.ReadAllBytes(assembly));
        held.Dispose();
        var outputs = new[] { waiting, build, served }.Select(static nwc => nwc.StandardOutput.ReadToEnd() + nwc.StandardError.ReadToEnd()).ToArray();
        foreach (var nwc in new[] { waiting, build, served }) nwc.WaitForExit();

        Assert.True((waiting.ExitCode, build.ExitCode, served.ExitCode) == (0, 0, 1), string.Join(Environment.NewLine, outputs));
        Assert.Contains("NetWasm: Waiting for another compile of this project to end...", outputs[0] + outputs[1], StringComparison.Ordinal);
        // Its request was taken.
        Assert.Contains(ProjectTaker.TakenOver, outputs[2], StringComparison.Ordinal);
        plain.Build();
        Assert.Equal(plain.Outputs(), watched.Outputs());
        // The first edit after such a build is served as any other.
        foreach (var project in new[] { watched, plain })
        {
            project.Build();
            project.Edit(Compile(0));
        }
        loaded = watched.Needed;
        watched.Build();
        plain.Build();
        Assert.Equal(loaded, watched.Loaded);
        Assert.Equal(plain.Outputs(), watched.Outputs());
    }

    // `mv app app.bak; cp -r app.bak app`: the copy's file names the process too, which went along to app.bak.
    [Fact]
    public void ACopyOfARenamedProjectIsCompiledItself()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "There a project cannot be renamed while its loaded compiler works, and one that waits does not go along.");
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        using var plain = new WatchedProject(_assets, "wasm32", loads: false, "plain");
        foreach (var project in new[] { watched, plain })
        {
            project.Edit(Compile(0));
            project.Build();
        }
        var loaded = watched.Needed;
        var renamed = watched.Folder + ".bak";
        Directory.Move(watched.Folder, renamed);
        CopyFolder(renamed, watched.Folder);
        var before = File.ReadAllBytes(Path.Combine(renamed, "bin", "app.wasm"));

        foreach (var project in new[] { watched, plain })
        {
            project.Edit(Compile(1));
            project.Build();
        }

        Assert.Equal(plain.Outputs(), watched.Outputs());
        Assert.Equal(before, File.ReadAllBytes(Path.Combine(renamed, "bin", "app.wasm")));
        Assert.NotEqual(loaded, watched.Loaded);
        Assert.False(WatchedProject.IsRunning(loaded.Process));
    }

    // A build that may not look at the process, as one of an administrator, deletes the file and starts another.
    [Fact]
    public void OneWhoseFileIsGoneEndsByItself()
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        watched.Edit(Compile(0));
        watched.Build();
        var loaded = watched.Needed;
        var before = watched.Files().Where(static file => Path.GetFileName(file.Key) != "loaded-compiler.json").ToDictionary();

        File.Delete(watched.NotePath);

        Assert.True(RunningProcesses.Exits.Wait(loaded.Process, TimeSpan.FromSeconds(60)));
        Assert.Equal(before, watched.Files());
    }

    // The nwc that started it was ended before it wrote the file.
    [Fact]
    public void OneThatNoFileNamesEnds()
    {
        using var watched = new WatchedProject(_assets, "wasm32", loads: true, "watched");
        var start = new LoadedCompilerStart(Guid.NewGuid().ToString("N"), "obj/loaded-compiler.json", "server.json", new(typeof(LoadedCompilerStart).Assembly.Location, [], AppContext.BaseDirectory, watched.Folder), ["obj/App.dll", "-out:bin/app.wasm"]);

        using var process = watched.Start(JsonSerializer.Serialize(start, LoadedCompilerStartJsonContext.Default.LoadedCompilerStart), "stay", "-nologo");

        Assert.True(process.WaitForExit(60_000));
        Assert.Equal(0, process.ExitCode);
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + start.Name)));
        Assert.Equal(["server.json"], Directory.GetFiles(watched.Folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName));
    }

    public void Dispose() => _assets.Dispose();

    // Those connected to its pipe: each has a line with the pipe's file, and 03 for a connection.
    private static int Clients(LoadedCompilerNote loaded)
    {
        var pipe = " " + new PipeFileLocator().Locate(loaded.Name);
        return File.ReadLines("/proc/net/unix").Count(line => line.EndsWith(pipe, StringComparison.Ordinal) && line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[5] == "03");
    }

    private static bool Reads(int process, string file)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries($"/proc/{process}/fd").Any(open => new FileInfo(open).LinkTarget == file);
        }
        // It ended, or closed one of them meanwhile; one that is just ending may not be looked at.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Returns once the nwc that waited for the process has decided what to do.
    private sealed class Killer(Func<bool> decides) : IProcessEnder
    {
        public bool HasDecided { get; private set; }

        public void End(RunningProcess process)
        {
            new ProcessEnder(RunningProcesses.Reader).End(process);
            HasDecided = decides();
        }
    }

    private static void AskWithoutConfirming(WatchedProject project, LoadedCompilerNote loaded)
    {
        using var client = new PipeConnector().Connect(loaded.Name, TimeSpan.FromSeconds(30))!;
        new MessageWriter().Write(client, JsonSerializer.SerializeToUtf8Bytes(project.Request(loaded), LoadedCompilerJsonContext.Default.LoadedCompilerRequest), TimeSpan.FromSeconds(5));
        foreach (var kind in new[] { LoadedCompilerAnswerKind.Accepted, LoadedCompilerAnswerKind.Compiled })
        {
            var answer = new MessageReader().Read(client, LoadedCompilerAnswer.Longest, TimeSpan.FromSeconds(120));
            WatchedProject.AssertAnswer(kind, JsonSerializer.Deserialize(answer, LoadedCompilerJsonContext.Default.LoadedCompilerAnswer));
        }
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    // On Windows an open file could not be written or deleted. Linux tells which ones a process has open.
    private static void AssertNoOpenFiles(WatchedProject project)
    {
        if (!OperatingSystem.IsLinux()) return;
        var open = Directory.EnumerateFileSystemEntries($"/proc/{project.Needed.Process.Id}/fd").Select(static path => new FileInfo(path).LinkTarget).OfType<string>();
        Assert.DoesNotContain(open, path => path.StartsWith(Path.GetDirectoryName(project.Folder)!, StringComparison.Ordinal));
    }

    private string Compile(int version) => _assets.CompileSource("App", Source(version));

    // The digests that nwc took while it wrote are those of the files. An edit that changes no names has neither.
    private static void AssertNamesItsFiles(string folder)
    {
        Assert.Equal(new(Digest("type"), Digest("method")), JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(folder, "app.wasm.names.json")), LoadedCompilerJsonContext.Default.NameDigests));

        NameDigest? Digest(string kind)
        {
            var path = Path.Combine(folder, $"app.wasm.{kind}-symbols");
            if (!File.Exists(path)) return null;
            var bytes = File.ReadAllBytes(path);
            return new(bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        }
    }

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
