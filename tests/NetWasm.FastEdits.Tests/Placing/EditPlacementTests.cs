// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Placing;
using NetWasm.Hosting.Build.HotReload;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.FastEdits.Tests.Placing;

// A build whose page is at edit 1, and what nwc writes for edit 2.
public sealed class EditPlacementTests : IDisposable
{
    private static readonly HotReloadRecordFormatter Records = new();
    private static readonly HotReloadProgram OtherProgram = new(new("Other.wasm", "browser/Other.wasm"), new("Other", "x", "x", null, null), null, null);
    private readonly TestFolder _folder = new();
    private readonly EditSite _site;

    public EditPlacementTests()
    {
        _site = new(Path("bin/App.core.wasm"), Path("bin/interop.json"), Path("obj/App.metadata.json"), Path("bin/App.wasm"), "browser/App.wasm",
            Path("bin/App.wasm.type-symbols"), Path("bin/App.wasm.method-symbols"), Path("obj/startup.json"), Path("obj/record.json"), "browser/netwasm.hot-reload.json");
        foreach (var (folder, text) in new[] { ("bin", "1"), ("edit", "2") })
        {
            _folder.Write($"{folder}/App.core.wasm.patch.wasm", "patch " + text);
            _folder.Write($"{folder}/App.core.wasm.load.wasm", "load " + text);
            _folder.Write($"{folder}/App.core.wasm.hot-reload.json", Build(text));
            _folder.Write($"{folder}/App.wasm.type-symbols", "types " + text);
            _folder.Write($"{folder}/App.wasm.method-symbols", "methods " + text);
            _folder.Write($"{folder}/interop.json", "imports");
            _folder.Write(folder == "bin" ? "obj/App.metadata.json" : "edit/App.metadata.json", "features");
        }
        _folder.Write("edit/App.core.wasm.names.json", Names("types 2".Length, "methods 2".Length));
        _folder.Write("bin/App.wasm", "module");
        _folder.Write("index.html", "page");
        foreach (var suffix in (string[])[".patch.wasm", ".load.wasm", ".hot-reload.json"]) File.Copy(_site.CoreModule + suffix, _site.Module + suffix);
        _folder.Write("obj/startup.json", Startup("types 1", "methods 1"));
        _folder.Write("obj/record.json", Record());
    }

    public void Dispose() => _folder.Dispose();

    // The files are those that the steps of a build make of the same output of nwc.
    [Fact]
    public void AnEditIsPlacedAsABuildPlacesIt()
    {
        Place();

        foreach (var module in new[] { _site.CoreModule, _site.Module })
        {
            Assert.Equal("patch 2", File.ReadAllText(module + ".patch.wasm"));
            Assert.Equal("load 2", File.ReadAllText(module + ".load.wasm"));
            Assert.Equal(Build("2"), File.ReadAllText(module + ".hot-reload.json"));
        }
        Assert.Equal("types 2", File.ReadAllText(_site.TypeSymbols!));
        Assert.Equal("methods 2", File.ReadAllText(_site.MethodSymbols!));
        Assert.Equal(Startup("types 2", "methods 2"), File.ReadAllText(_site.Startup));
        Assert.Equal(Record(), File.ReadAllText(_site.Record));
        Assert.Contains("\"build\": \"2\"", File.ReadAllText(_site.Record));
    }

    // Once the page sees the record it reads all the others.
    [Fact]
    public void TheRecordComesLast()
    {
        var placement = Plan();

        Assert.Equal(_site.Startup, placement.Written[0].Path);
        Assert.Equal(_site.Record, placement.Written[^1].Path);
    }

    [Fact]
    public void NothingChangesBeforeItIsPlaced()
    {
        var before = Files();

        Plan();

        Assert.Equal(before, Files());
    }

    // The page starts again with the load patch, and must not take the patch of the edit before.
    [Fact]
    public void AnEditThatNeedsANewStartHasNoPatch()
    {
        File.Delete(Path("edit/App.core.wasm.patch.wasm"));
        _folder.Write("edit/App.core.wasm.hot-reload.json", Build("2", restart: "C.M was removed"));

        Place();

        Assert.False(File.Exists(_site.Module + ".patch.wasm"));
        Assert.False(File.Exists(_site.CoreModule + ".patch.wasm"));
        Assert.Contains("C.M was removed", File.ReadAllText(_site.Record));
        Assert.Equal(Record(), File.ReadAllText(_site.Record));
    }

    // As after an edit that only moves lines.
    [Fact]
    public void AnEditWithoutNewCodeBringsItsNames()
    {
        File.Delete(Path("edit/App.core.wasm.patch.wasm"));
        File.Delete(Path("edit/App.core.wasm.load.wasm"));
        _folder.Write("edit/App.core.wasm.hot-reload.json", Build("1"));
        var record = File.ReadAllText(_site.Record);

        Place();

        Assert.Equal("patch 1", File.ReadAllText(_site.Module + ".patch.wasm"));
        Assert.Equal(record, File.ReadAllText(_site.Record));
        Assert.Equal("methods 2", File.ReadAllText(_site.MethodSymbols!));
        Assert.Equal(Startup("types 2", "methods 2"), File.ReadAllText(_site.Startup));
    }

    [Fact]
    public void AProgramWithoutNamesGetsNone()
    {
        new EditPlacer(new ChangedFileWriter()).Place(Planner().Plan(Path("edit"), _site with { TypeSymbols = null, MethodSymbols = null }));

        Assert.Equal("types 1", File.ReadAllText(_site.TypeSymbols!));
        Assert.Equal(Startup("types 1", "methods 1"), File.ReadAllText(_site.Startup));
        Assert.Equal("patch 2", File.ReadAllText(_site.Module + ".patch.wasm"));
    }

    [Theory]
    [InlineData("edit/interop.json", "other imports", "the edit changes what the program takes from its host or gives to it")]
    [InlineData("edit/App.metadata.json", "other features", "the edit changes what the program takes from its host or gives to it")]
    [InlineData("edit/App.core.wasm.hot-reload.json", """{"program":"App","build":"2","module":"2","from":"1","restart":null}""", "the edit needs the whole module")]
    [InlineData("edit/App.core.wasm.hot-reload.json", null, "App.core.wasm has no record of its build")]
    [InlineData("edit/App.core.wasm.patch.wasm", null, "nwc made no patch of the edit")]
    [InlineData("edit/App.core.wasm.load.wasm", null, "nwc made no patch of the edit")]
    [InlineData("obj/record.json", """{"site":"site","programs":{}}""", "the last build's record does not have App")]
    public void WhatABuildDoesMoreForIsLeftToIt(string file, string? text, string reason)
    {
        if (text is null) File.Delete(Path(file));
        else _folder.Write(file, text);

        Assert.EndsWith(reason, Assert.Throws<BuildNeededException>(Plan).Message);
    }

    [Theory]
    [InlineData(8, 9, "nwc wrote another App.wasm.type-symbols than it says")]
    [InlineData(7, 8, "nwc wrote another App.wasm.method-symbols than it says")]
    public void NamesOfAnotherLengthAreNotPlaced(long types, long methods, string reason)
    {
        _folder.Write("edit/App.core.wasm.names.json", Names(types, methods));

        Assert.Equal(reason, Assert.Throws<BuildNeededException>(Plan).Message);
    }

    // The names are there all the same.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"Types\":{\"Length\":7,")]
    [InlineData("""{"Types":null,"Methods":null}""")]
    [InlineData("""{"Types":{"Length":7},"Methods":{"Length":9,"Sha256":"00"}}""")]
    public void NamesWithoutADigestOfNwcGetOne(string? note)
    {
        File.Delete(Path("edit/App.core.wasm.names.json"));
        if (note is not null) _folder.Write("edit/App.core.wasm.names.json", note);

        Place();

        Assert.Equal("types 2", File.ReadAllText(_site.TypeSymbols!));
        Assert.Equal("methods 2", File.ReadAllText(_site.MethodSymbols!));
        Assert.Equal(Startup("types 2", "methods 2"), File.ReadAllText(_site.Startup));
    }

    [Fact]
    public void NamesThatNwcLeftAsTheyAreStay()
    {
        File.Delete(Path("edit/App.wasm.type-symbols"));
        File.Delete(Path("edit/App.wasm.method-symbols"));
        _folder.Write("edit/App.core.wasm.names.json", """{"Types":null,"Methods":null}""");

        Place();

        Assert.Equal("types 1", File.ReadAllText(_site.TypeSymbols!));
        Assert.Equal("methods 1", File.ReadAllText(_site.MethodSymbols!));
        Assert.Equal(Startup("types 1", "methods 1"), File.ReadAllText(_site.Startup));
        Assert.Equal("patch 2", File.ReadAllText(_site.Module + ".patch.wasm"));
    }

    // Only the note says that they were left. Without it something went wrong, and a build follows.
    [Fact]
    public void NamesThatAreMissingWithoutAWordAreAnError()
    {
        File.Delete(Path("edit/App.wasm.type-symbols"));
        File.Delete(Path("edit/App.core.wasm.names.json"));

        Assert.Throws<FileNotFoundException>(Plan);
    }

    // To hash them again would hide this, so the test's digest is not that of the file.
    [Fact]
    public void TheDigestsOfNwcAreTaken()
    {
        _folder.Write("edit/App.core.wasm.names.json", JsonSerializer.Serialize(new(new(7, Sha("one")), new(9, Sha("other"))), LoadedCompilerJsonContext.Default.NameDigests));

        Place();

        Assert.Equal(Startup("one", "other"), File.ReadAllText(_site.Startup));
    }

    private static string Names(long types, long methods) => JsonSerializer.Serialize(new(new(types, Sha("types 2")), new(methods, Sha("methods 2"))), LoadedCompilerJsonContext.Default.NameDigests);

    private static string Build(string build, string? restart = null) =>
        $$"""{"program":"App","build":"{{build}}","module":"0","from":"0","restart":{{(restart is null ? "null" : $"\"{restart}\"")}}}""";

    private static string Sha(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string Startup(string types, string methods) => new HostFileJsonWriter().Write([
        new("App.wasm", "program", Sha("module"), 1), new("App.wasm.type-symbols", "type-names", Sha(types), 1), new("App.wasm.method-symbols", "stack-trace-names", Sha(methods), 1)]);

    // What a build of the same files writes, with another program that stays as it is. If it had another digest of the site, the page
    // would load again after the build.
    private string Record()
    {
        HotReloadSiteFile[] files =
        [
            new(_site.Module, "browser/App.wasm"), new(_site.TypeSymbols!, "browser/App.wasm.type-symbols"), new(_site.MethodSymbols!, "browser/App.wasm.method-symbols"),
            new(_site.Startup, "browser/startup.json"), new(Path("index.html"), "index.html"),
        ];
        var programs = new HotReloadProgramReader().Read(files);
        return Records.Format(new SiteDigestCalculator().Calculate(files, programs), "browser/netwasm.hot-reload.mjs", [.. programs, OtherProgram]);
    }

    private static EditPlacementPlanner Planner() =>
        new(new HotReloadProgramReader(), new HotReloadRecordUpdater(), new StartupFileUpdater(new HostFileJsonWriter()), new NameDigestReader());

    private EditPlacement Plan() => Planner().Plan(Path("edit"), _site);

    private void Place() => new EditPlacer(new ChangedFileWriter()).Place(Plan());

    private string Path(string name) => System.IO.Path.Combine(_folder.Root, name);

    private ImmutableSortedDictionary<string, string> Files() =>
        Directory.GetFiles(_folder.Root, "*", SearchOption.AllDirectories).ToImmutableSortedDictionary(static file => file, File.ReadAllText);
}
