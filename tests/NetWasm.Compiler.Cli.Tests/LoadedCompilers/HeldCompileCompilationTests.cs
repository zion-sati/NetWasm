// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.KeptPrograms;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// An edit compiled over a last compile that is in memory alone: the kept files it was read from are damaged by then.
public sealed class HeldCompileCompilationTests : IDisposable
{
    private const string First = """public static int Run(int value) => Text(value).Length; private static string Text(int value) => "first" + value;""";
    private const string Body = """public static int Run(int value) => Text(value).Length + 3; private static string Text(int value) => "second text" + value;""";
    private const string Method = """public static int Run(int value) => Text(value).Length + Added(value); private static string Text(int value) => "first" + value; private static int Added(int value) => value * 2;""";
    private const string Second = """public static int Run(int value) => Text(value).Length + Added(value) + Other(value).Length; private static string Text(int value) => "first" + value; private static int Added(int value) => value * 2; private static string Other(int value) => "other" + value;""";
    private const string Changed = """public static int Run(int value) => Text(value).Length + Added(value) + Other(value).Length; private static string Text(int value) => "first" + value; private static int Added(int value) => value * 3; private static string Other(int value) => "an other one" + value;""";
    // Without a method that the first compile had, which its plans name.
    private const string Alone = """public static int Run(int value) => value.ToString().Length;""";
    private const string AloneWithMore = """public static int Run(int value) => value.ToString().Length + More(value); private static int More(int value) => value + 4;""";
    // Its body needs a function that the program had not.
    private const string Called = """public static int Run(int value) => Text(value).Length + System.Math.Clamp(value, 1, 9) + ((object)Text(value)).GetHashCode(); private static string Text(int value) => "first" + value;""";
    // The compile a kept file is of, at its end.
    private const int CompileId = 16;
    private static readonly Regex InFolder = new("^(|-[a-z]+:)(bin|obj)/");
    private static readonly string[] Damaged = ["inputs.bin", "module.wasm", "functions.bin", "type-symbols.bin", "method-symbols.bin"];
    private readonly TestAssets _assets = TestAssets.Create();
    private readonly WorkAfterAnswer _work = new();
    private bool _isStopped;

    [Theory]
    [InlineData(Body, "wasm32", true)]
    [InlineData(Body, "wasm64", true)]
    [InlineData(Method, "wasm32", false)]
    [InlineData(Method, "wasm64", false)]
    public void TheHeldCompileIsUsed(string edit, string platform, bool usesPlans)
    {
        using var held = Built(platform, "held");
        using var plain = Built(platform, "plain");
        var last = Read(held)!;

        foreach (var project in new[] { held, plain }) project.Edit(Compile(edit));
        Build(plain);
        var plans = File.ReadAllBytes(Kept(held, "plans.bin"));
        // An edit that adds a method has its plans decoded again, over the definitions there are now.
        foreach (var name in usesPlans ? [.. Damaged, "plans.bin"] : Damaged) File.WriteAllBytes(Kept(held, name), [1, 2, 3]);
        var before = Directory.EnumerateFiles(Kept(held, "")).ToDictionary(static path => path, File.ReadAllBytes);

        Assert.Equal(0, ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new Free(), new(last, new(), _work)));

        // The build has its files, and those for the next edit are written after it.
        Assert.Equal(plain.Outputs(), held.Outputs());
        Assert.Equal(before, Directory.EnumerateFiles(Kept(held, "")).ToDictionary(static path => path, File.ReadAllBytes));
        // Which need the plans of the last compile again.
        File.WriteAllBytes(Kept(held, "plans.bin"), plans);
        while (_work.Steps.TryDequeue(out var step)) step();
        WatchedProject.AssertSame(plain.Kept(), held.Kept());
        Assert.Equal(plans[..^CompileId], File.ReadAllBytes(Kept(held, "plans.bin"))[..^CompileId]);
    }

    // Nothing of an edit's own may get into them, however many there are, or the next edit would be compiled with it.
    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void ThePlansThatPassFromEditToEditAreTheOnesOnTheDisk(string platform)
    {
        using var held = Built(platform, "held");
        using var plain = Built(platform, "plain");
        using var anew = Built(platform, "anew");
        var slot = new HeldCompileSlot();
        var first = Read(held, slot)!.Plans!;
        var plans = first.Plans;
        List<bool> carried = [], keysFound = [];
        // An edit parses its own assembly, and no other one.
        var others = slot.Assemblies.ByPath.Values.Where(static assembly => assembly.Assembly.Identity.Name != "App").ToArray();
        Assert.Contains(others, static assembly => assembly.Assembly.Identity.Name == "NetWasm.CoreLib");
        foreach (var edit in new[] { Body, First, Called, Method, Second, Changed, Body, Second, Alone, AloneWithMore })
        {
            // Before the edit, as its plans are over the assemblies of the last compile.
            var other = new HeldCompileSlot();
            Assert.NotNull(Read(anew, other)!.Plans);
            foreach (var project in new[] { held, plain, anew }) project.Edit(Compile(edit));
            Build(plain);
            foreach (var (project, state) in new[] { (held, slot), (anew, other) })
            {
                Assert.Equal(0, ServedCompileComposition.Run(Arguments(project), new RecordingConsole(), new Free(), new(state.Compile ?? Read(project, state), state, _work)));
                while (_work.Steps.TryDequeue(out var step)) step();
            }

            Assert.Equal(plain.Outputs(), held.Outputs());
            WatchedProject.AssertSame(plain.Kept(), held.Kept());
            carried.Add(ReferenceEquals(plans, slot.Plans!.Plans));
            plans = slot.Plans.Plans;
            AssertHeldAsOnTheDisk(held, slot);
            AssertAreTheOnesOnTheDisk(held, slot.Assemblies, others);
            Assert.Same(first, slot.Plans);
            Assert.Same(plans, slot.Plans.Plans);
            // The keys that types were found by in the edits before are those that this one alone finds.
            keysFound.Add(!other.Plans!.Keys.Keys.IsEmpty);
            foreach (var (type, keys) in other.Plans.Keys.Keys) Assert.Equal(ModelText.Of(keys), ModelText.Of(slot.Plans.Keys.Keys[type]));
        }
        // An edit that adds a method has them decoded over the definitions there are from then on. One that takes some away does not, and
        // neither does one that brings those back as they were.
        Assert.Equal([true, true, true, false, false, true, true, true, true, false], carried);
        // Only an edit whose methods make a virtual call looks for the types it may be made on.
        Assert.Equal([false, false, true, false, false, false, false, false, false, false], keysFound);
    }

    // The class is not in the edited assembly any more, and the running program may have objects of it. The file from before is kept for as long.
    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void TheFileOfTheLastBuildIsKeptWhileAClassOfItIsGone(string platform)
    {
        const string Shape = """ public sealed class Shape { public int Sides; }""";
        using var held = new WatchedProject(_assets, platform, loads: false, "held");
        held.Edit(Compile(First + Shape));
        Build(held);
        var slot = new HeldCompileSlot();
        Assert.Empty(Serve(Body + Shape));
        var size = new FileInfo(Kept(held, "inputs.bin")).Length;
        var before = File.ReadAllBytes(Path.Combine(held.Folder, "obj", "App.dll"));
        for (var edit = 0; edit < 10; edit++)
        {
            var image = Assert.Single(Serve(Body));
            Assert.Equal("App", image.Assembly);
            Assert.Equal(before, image.Bytes);
            Assert.Single(image.Types);
            if (edit == 0)
            {
                // It stays the same file when more edits follow, and another process reads it.
                Assert.Equal(before, Assert.Single(Serve(First)).Bytes);
                AssertHeldAsOnTheDisk(held, slot);
            }

            Assert.Empty(Serve(Body + Shape));
            Assert.Equal(size, new FileInfo(Kept(held, "inputs.bin")).Length);
        }

        ImmutableArray<OlderImage> Serve(string edit)
        {
            var last = slot.Compile ?? Read(held, slot);
            held.Edit(Compile(edit));
            Assert.Equal(0, ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new Free(), new(last, slot, _work)));
            while (_work.Steps.TryDequeue(out var step)) step();
            return slot.Inputs.Last!.Inputs.OlderImages;
        }
    }

    // Without the right one, what is gone can't be told, so nothing of the last compile is used.
    [Theory]
    [InlineData("cut off")]
    [InlineData("another build's")]
    public void ADamagedFileOfTheLastBuildLeadsToANormalBuild(string damage)
    {
        const string Shape = """ public sealed class Shape { public int Sides; }""";
        using var held = new WatchedProject(_assets, "wasm32", loads: false, "held");
        held.Edit(Compile(First + Shape));
        Build(held);
        var last = Read(held)!;
        var slot = new HeldCompileSlot();
        Assert.NotNull(Read(held, slot));
        held.Edit(Compile(First));
        Assert.Equal(0, ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new Free(), new(last, slot, _work)));
        while (_work.Steps.TryDequeue(out var step)) step();
        var image = Assert.Single(slot.Inputs.Last!.Inputs.OlderImages);
        var inputs = File.ReadAllBytes(Kept(held, "inputs.bin"));
        var at = inputs.AsSpan().IndexOf(image.Bytes.AsSpan());
        Assert.True(at > 0);
        // The compile's own number follows it.
        if (damage == "cut off") inputs = [.. inputs[..(at + image.Bytes.Length / 2)], .. inputs[^CompileId..]];
        else inputs[at + image.Bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(Kept(held, "inputs.bin"), inputs);

        held.Edit(Compile(Body));
        Assert.Throws<FullCompileNeededException>(() => ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new Free(), new(Read(held), new(), _work)));
        Build(held);

        using var clean = new WatchedProject(_assets, "wasm32", loads: false, "clean");
        clean.Edit(Compile(Body));
        Build(clean);
        Assert.Equal(clean.Outputs()["app.wasm"], held.Outputs()["app.wasm"]);
    }

    // The held plans serve an edit that removes a method, unless they name it: a host's way into the app would stay.
    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void AnEditThatRemovesAMethodThePlansNameIsNotServed(string platform)
    {
        const string Entered = """[System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "entered")] public static int Entered() => 4;""";
        using var held = Entering("held");
        using var plain = Entering("plain");
        var last = Read(held)!;
        Assert.NotNull(last.Plans);

        foreach (var project in new[] { held, plain }) project.Edit(Compile(Body));

        // The held plans name the method, and nothing reads them again: the loaded compiler leaves the edit to a compile of the whole.
        Assert.Throws<FullCompileNeededException>(() =>
            ServedCompileComposition.Run([.. Arguments(held), Layout(held)], new RecordingConsole(), new Free(), new(last, new(), _work)));

        Build(held, Layout(held));
        Build(plain, Layout(plain));
        Assert.Equal(plain.Outputs(), held.Outputs());

        // A module that a host calls into comes with its layout.
        static string Layout(WatchedProject project) => $"-runtimelayout:{Path.Combine(project.Folder, "bin", "app.layout")}";

        WatchedProject Entering(string folder)
        {
            var project = new WatchedProject(_assets, platform, loads: false, folder);
            project.Edit(Compile(First + Entered));
            Build(project, Layout(project));
            return project;
        }
    }

    // What the next edit starts from passes from this one to it in memory, and is what a new nwc would read.
    private static void AssertHeldAsOnTheDisk(WatchedProject project, HeldCompileSlot slot)
    {
        var kept = slot.Compile!;
        Assert.Equal(slot.Plans!.Compile, slot.Read);
        var next = Read(project, slot)!;
        var read = Read(project)!;
        Assert.Equal(ModelText.Of(read.Kept), ModelText.Of(kept.Kept));
        Assert.Same(next.Inputs, kept.Inputs);
        Assert.Same(next.Functions, kept.Functions);
        Assert.Same(next.Plans, kept.Plans);
        Assert.Equal(ModelText.Of(read.Plans!.Plans), ModelText.Of(next.Plans!.Plans));
        Assert.Same(slot.Inputs.Last, next.Inputs);
        Assert.NotEmpty(next.Inputs.Inputs.Contributions);
        Assert.Equal(ModelText.Of(read.Inputs), ModelText.Of(next.Inputs));
        Assert.Same(slot.Functions!.Decoded, next.Functions);
        var functions = ModelText.Of(read.Functions);
        Assert.Contains("Watched.Program", functions, StringComparison.Ordinal);
        Assert.Equal(functions, ModelText.Of(next.Functions));
    }

    private static void AssertAreTheOnesOnTheDisk(WatchedProject project, HeldAssemblies held, HeldAssembly[] others)
    {
        Assert.Subset(held.ByPath.Values.ToHashSet(), others.ToHashSet());
        var slot = new HeldCompileSlot();
        Read(project, slot);
        Assert.Equal(slot.Assemblies.ByPath.Keys.Order(), held.ByPath.Keys.Order());
        var edited = held.ByPath.Single(static assembly => assembly.Value.Assembly.Identity.Name == "App");
        Assert.Equal(Describe(slot.Assemblies.ByPath[edited.Key]), Describe(edited.Value));

        static string Describe(HeldAssembly assembly) => ModelText.Of(new
        {
            assembly.Assembly.Types,
            assembly.Assembly.Fields,
            assembly.Assembly.Methods,
            assembly.Assembly.Properties,
            Module = assembly.Assembly.Reader.GetGuid(assembly.Assembly.Reader.GetModuleDefinition().Mvid),
        });
    }

    // Each edit that no build makes has a folder of its own, and the assembly of the one before is not needed any more.
    [Fact]
    public void AfterEditsInFoldersOnlyTheAssembliesOfTheLastOneAreHeld()
    {
        using var held = Built("wasm32", "held");
        using var plain = Built("wasm32", "plain");
        var slot = new HeldCompileSlot();
        var last = Read(held, slot);
        var others = slot.Assemblies.ByPath.Values.Where(static assembly => assembly.Assembly.Identity.Name != "App").ToArray();
        Assert.NotEmpty(others);
        foreach (var (edit, isKept) in new[] { (Body, true), (Method, true), (Second, false), (First, true), (Changed, true) })
        {
            var before = slot.Assemblies;
            var assembly = Compile(edit);
            var name = held.EditAlone(assembly);

            Assert.Equal(0, ServedCompileComposition.Run([.. Arguments(held), "-loadpatch+", $"-edit:{name}"], new RecordingConsole(), new Free(), new(last, slot, _work)));
            Assert.Same(before, slot.Assemblies);
            if (!isKept)
            {
                _work.Steps.Clear();
                last = Read(held, slot);
                Assert.Same(before, slot.Assemblies);
                continue;
            }
            while (_work.Steps.TryDequeue(out var step)) step();
            var after = slot.Assemblies.ByPath.ToArray();
            // Nothing is parsed for it, neither again nor from another folder.
            last = Read(held, slot);

            Assert.Equal(after.Order(ByPath), slot.Assemblies.ByPath.Order(ByPath));
            Assert.Equal(others.ToHashSet(), after.Select(static assembly => assembly.Value).Where(static assembly => assembly.Assembly.Identity.Name != "App").ToHashSet());
            Assert.Equal(Path.Combine(held.EditFolder(name), "App.dll"), Path.GetFullPath(Assert.Single(after, static assembly => assembly.Value.Assembly.Identity.Name == "App").Key));
            plain.Edit(assembly);
            Build(plain, "-loadpatch+");
            var (expected, outputs) = (plain.Outputs(), held.EditOutputs(name));
            foreach (var patch in new[] { "app.wasm.patch.wasm", "app.wasm.load.wasm" }) Assert.Equal(expected[patch], outputs[patch]);
        }
    }

    // A compiler that starts after an edit finds the assembly of the last build where it looks, so it has no plans. It decodes them for one edit.
    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void OneThatStartsAfterAnEditHoldsThePlansFromItsFirstEditOn(string platform)
    {
        using var held = Built(platform, "held");
        using var plain = Built(platform, "plain");
        Edit(Method, new());
        var slot = new HeldCompileSlot();
        Assert.Null(Read(held, slot)!.Plans);

        Edit(Second, slot);
        var plans = slot.Plans!.Plans;
        Assert.Same(slot.Plans, slot.Compile!.Plans);
        Assert.Equal(ModelText.Of(Read(plain)!.Plans!.Plans), ModelText.Of(plans));

        Edit(Changed, slot);
        Assert.Same(plans, slot.Plans.Plans);
        Assert.Same(slot.Plans, slot.Compile!.Plans);

        void Edit(string edit, HeldCompileSlot state)
        {
            var assembly = Compile(edit);
            var name = held.EditAlone(assembly);
            Assert.Equal(0, ServedCompileComposition.Run([.. Arguments(held), "-loadpatch+", $"-edit:{name}"], new RecordingConsole(), new Free(), new(state.Compile ?? Read(held, state), state, _work)));
            while (_work.Steps.TryDequeue(out var step)) step();
            plain.Edit(assembly);
            Build(plain, "-loadpatch+");
            var (expected, outputs) = (plain.Outputs(), held.EditOutputs(name));
            foreach (var patch in new[] { "app.wasm.patch.wasm", "app.wasm.load.wasm" }) Assert.Equal(expected[patch], outputs[patch]);
        }
    }

    private static readonly Comparer<KeyValuePair<string, HeldAssembly>> ByPath = Comparer<KeyValuePair<string, HeldAssembly>>.Create(static (one, other) => string.CompareOrdinal(one.Key, other.Key));

    // An analyzer may refuse an edit that is compiled already. The page then goes from the edit before to the one after.
    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void AnEditAfterADroppedOneFollowsTheOneBefore(string platform)
    {
        using var dropped = Built(platform, "dropped");
        using var plain = Built(platform, "plain");
        var before = dropped.Files().Where(static file => !file.Key.StartsWith("bin", StringComparison.Ordinal)).ToDictionary();
        var assembly = Path.Combine("obj", "App.dll");
        dropped.Edit(Compile(Body));
        Assert.Equal(0, ServedCompileComposition.Run(Arguments(dropped), new RecordingConsole(), new Free(), new(Read(dropped), new(), _work)));
        Assert.NotEmpty(_work.Steps);
        _work.Steps.Clear();
        // Only the edit itself and what the build has of it.
        Assert.Equal([assembly], dropped.Files().Where(static file => !file.Key.StartsWith("bin", StringComparison.Ordinal)).Except(before).Select(static file => file.Key));

        foreach (var project in new[] { dropped, plain }) project.Edit(Compile(Method));
        Build(plain);
        Assert.Equal(0, ServedCompileComposition.Run(Arguments(dropped), new RecordingConsole(), new Free(), new(Read(dropped), new(), _work)));
        while (_work.Steps.TryDequeue(out var step)) step();

        Assert.Equal(plain.Outputs(), dropped.Outputs());
        WatchedProject.AssertSame(plain.Kept(), dropped.Kept());
    }

    // It is killed at any of the files it writes once the answer is given. The next build starts from the compile before, or from
    // nothing, and never from a mix of two.
    [Fact]
    public void ACompileThatIsNotKeptWholeIsNotUsed()
    {
        using var kept = Edited("kept", int.MaxValue);
        using var before = Edited("before", 0);
        using var none = Edited("none", 0);
        File.Delete(Kept(none, "facts.bin"));
        List<Dictionary<string, string>> allowed = [];
        foreach (var project in new[] { kept, before, none }) allowed.Add(Next(project));

        var files = 0;
        for (var isWhole = false; !isWhole; files++)
        {
            using var project = Edited($"stopped-{files}", files);
            isWhole = _work.Steps.Count == 0 && !_isStopped;
            _work.Steps.Clear();
            Assert.Contains(Next(project), allowed);
        }
        // Each file is looked at.
        Assert.InRange(files, 8, 40);

        // An edit whose kept files are written as far as the guard lets them.
        WatchedProject Edited(string folder, int writes)
        {
            var project = Built("wasm32", folder);
            var last = Read(project)!;
            project.Edit(Compile(Body));
            var guard = new Counting();
            Assert.Equal(0, ServedCompileComposition.Run(Arguments(project), new RecordingConsole(), guard, new(last, new(), _work)));
            guard.Left = writes;
            _isStopped = false;
            try
            {
                while (_work.Steps.TryDequeue(out var step)) step();
            }
            catch (LoadedCompilerReplacedException)
            {
                _isStopped = true;
            }
            return project;
        }

        Dictionary<string, string> Next(WatchedProject project)
        {
            project.Edit(Compile(Method));
            Build(project);
            return project.Outputs();
        }
    }

    // The page has an edit, and the compiler was ended while it wrote the files of it. The next edit starts from a whole compile or is left to
    // a build. The page takes a patch only if it runs the build that the patch starts from, and loads the program again otherwise.
    [Fact]
    public void AnEditAfterOneThatIsNotKeptWholeIsLeftToABuild()
    {
        var before = Next("before", 0, out var isWhole)!;
        Assert.False(isWhole);
        var after = Next("after", int.MaxValue, out isWhole)!;
        Assert.True(isWhole);
        // The page has the edit, and not the build that the first of these patches starts from. Its record says so.
        Assert.NotEqual(From(after), From(before));

        var (left, files) = (0, 1);
        for (isWhole = false; !isWhole; files++)
        {
            var next = Next($"stopped-{files}", files, out isWhole);
            if (next is null) left++;
            else Assert.Contains(next, new[] { before, after });
            if (isWhole) Assert.Equal(after, next);
        }
        // Each file is looked at.
        Assert.InRange(files, 8, 40);
        Assert.InRange(left, 5, files);

        static string From(Dictionary<string, string> files)
        {
            using var record = JsonDocument.Parse(Convert.FromHexString(files["app.wasm.hot-reload.json"]));
            return record.RootElement.GetProperty("from").GetString()!;
        }

        // Null for one that is left to a build.
        Dictionary<string, string>? Next(string folder, int writes, out bool isWhole)
        {
            using var project = Built("wasm32", folder);
            var guard = new Counting();
            Assert.Equal(0, Edit(project, Body, guard, _work));
            guard.Left = writes;
            isWhole = Finish();
            _work.Steps.Clear();

            var name = project.EditAlone(Compile(Method));
            try
            {
                Assert.Equal(0, ServedCompileComposition.Run([.. Arguments(project), "-loadpatch+", $"-edit:{name}"], new RecordingConsole(), new Free(), new(Read(project), new(), new())));
            }
            catch (FullCompileNeededException)
            {
                return null;
            }
            return Directory.EnumerateFiles(project.EditFolder(name)).Where(static path => Path.GetExtension(path) != ".pdb").ToDictionary(static path => Path.GetFileName(path)!, static path => Convert.ToHexString(File.ReadAllBytes(path)));
        }

        int Edit(WatchedProject project, string members, IProjectFilesGuard guard, WorkAfterAnswer work) =>
            ServedCompileComposition.Run([.. Arguments(project), "-loadpatch+", $"-edit:{project.EditAlone(Compile(members))}"], new RecordingConsole(), guard, new(Read(project), new(), work));

        bool Finish()
        {
            try
            {
                while (_work.Steps.TryDequeue(out var step)) step();
                return true;
            }
            catch (LoadedCompilerReplacedException)
            {
                return false;
            }
        }
    }

    // MSBuild would take it for the one it was.
    [Fact]
    public void APackageFileOfTheSameSizeAndTimeIsReadAgain()
    {
        const string Uses = """public static string Run(int value) => Package.Text.Value;""";
        var compiled = CompilePackage("first");
        var package = Path.Combine(Directory.CreateDirectory(Path.Combine(_assets.Directory, "package")).FullName, "Package.dll");
        File.Copy(compiled, package);
        using var held = new WatchedProject(_assets, "wasm32", loads: false, "held") { Packages = [package] };
        held.Edit(Compile(Uses, compiled));
        Build(held);
        var slot = new HeldCompileSlot();
        var last = Read(held, slot);
        Assert.NotNull(last);
        var first = slot.Assemblies.ByPath[package];
        var replaced = CompilePackage("other");
        var file = new FileInfo(package);
        var (size, time) = (file.Length, file.LastWriteTimeUtc);
        Assert.NotEqual(File.ReadAllBytes(replaced), File.ReadAllBytes(file.FullName));
        File.Copy(replaced, file.FullName, overwrite: true);
        File.SetLastWriteTimeUtc(file.FullName, time);
        file.Refresh();
        Assert.Equal((size, time), (file.Length, file.LastWriteTimeUtc));

        // An nwc of its own compiles it then. This one would leave the build as it is, had it not seen it.
        Assert.Throws<FullCompileNeededException>(() => ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new Free(), new(last, slot, _work)));
        // What it read goes with it, and the next one compares the file again.
        Assert.Same(first, slot.Assemblies.ByPath[package]);
        Assert.Empty(_work.Steps);

        string CompilePackage(string value) =>
            _assets.CompileSource("Package", $$"""namespace Package; public static class Text { public static string Value => "{{value}}"; }""");
    }

    [Fact]
    public void NothingIsHeldOfACompileThatIsNotWhole()
    {
        using var project = Built("wasm32", "held");
        File.Delete(Kept(project, "facts.bin"));
        Assert.Null(Read(project));

        using var other = new WatchedProject(_assets, "wasm32", loads: false, "none");
        other.Edit(Compile(First));
        Assert.Null(Read(other));

        // Two compiles wrote at once.
        using var mixed = Built("wasm32", "mixed");
        var inputs = File.ReadAllBytes(Kept(mixed, "inputs.bin"));
        inputs[^1] ^= 1;
        File.WriteAllBytes(Kept(mixed, "inputs.bin"), inputs);
        Assert.Null(Read(mixed));
    }

    public void Dispose() => _assets.Dispose();

    private WatchedProject Built(string platform, string folder)
    {
        var project = new WatchedProject(_assets, platform, loads: false, folder);
        project.Edit(Compile(First));
        Build(project);
        return project;
    }

    // As an nwc of its own, over the same command line.
    private static void Build(WatchedProject project, params string[] more)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().AddNetWasmCompilerCli(new RecordingConsole()).BuildServiceProvider();
        Assert.Equal(0, services.GetRequiredService<ICompilerCli>().Run([.. Arguments(project), .. more]));
    }

    private string Compile(string members, params string[] packages) => _assets.CompileSource("App", $$"""
        namespace Watched;
        public static class Program
        {
            [System.Runtime.InteropServices.JavaScript.JSExport("run")]
            {{members}}
        }
        """, packages);

    private static HeldCompile? Read(WatchedProject project, HeldCompileSlot? slot = null) =>
        ReadAheadComposition.Read(NwcTestArguments.Read(CompileCliOptions.Names, Arguments(project)), slot ?? new());

    // This process works in another folder than an nwc of the project.
    private static string[] Arguments(WatchedProject project) =>
        [.. project.Arguments.Select(argument => InFolder.Replace(argument, $"$1{project.Folder}/$2/"))];

    private static string Kept(WatchedProject project, string name) => Path.Combine(project.Folder, "obj", "units", "netwasm-units", name);

    private sealed class Counting : IProjectFilesGuard
    {
        public int Left { get; set; } = int.MaxValue;

        public void Check()
        {
            if (Left-- <= 0) throw new LoadedCompilerReplacedException();
        }
    }

    private sealed class Free : IProjectFilesGuard
    {
        public void Check()
        {
        }
    }
}
