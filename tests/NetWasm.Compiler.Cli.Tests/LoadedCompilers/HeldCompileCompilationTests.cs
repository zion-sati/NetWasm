// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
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
    // Its body needs a function that the program had not.
    private const string Called = """public static int Run(int value) => Text(value).Length + System.Math.Clamp(value, 1, 9); private static string Text(int value) => "first" + value;""";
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

        Assert.Equal(0, ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new(new Free(), last, _work)));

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
        var slot = new HeldCompileSlot();
        var first = Read(held, slot)!.Plans!;
        foreach (var edit in new[] { Body, First, Called, Body })
        {
            foreach (var project in new[] { held, plain }) project.Edit(Compile(edit));
            Build(plain);
            Assert.Equal(0, ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new(new Free(), Read(held, slot), _work)));
            while (_work.Steps.TryDequeue(out var step)) step();

            Assert.Equal(plain.Outputs(), held.Outputs());
            WatchedProject.AssertSame(plain.Kept(), held.Kept());
            Assert.Same(first, Read(held, slot)!.Plans);
            Assert.Equal(ModelText.Of(Read(held)!.Plans!.Plans), ModelText.Of(first.Plans));
        }

        // Another method has a definition of its own, which the plans have to name from then on.
        held.Edit(Compile(Method));
        Assert.Equal(0, ServedCompileComposition.Run(Arguments(held), new RecordingConsole(), new(new Free(), Read(held, slot), _work)));
        while (_work.Steps.TryDequeue(out var step)) step();
        Assert.NotSame(first, Read(held, slot)!.Plans);
        Assert.Equal(ModelText.Of(Read(held)!.Plans!.Plans), ModelText.Of(slot.Plans!.Plans));
    }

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
        Assert.Equal(0, ServedCompileComposition.Run(Arguments(dropped), new RecordingConsole(), new(new Free(), Read(dropped), _work)));
        Assert.NotEmpty(_work.Steps);
        _work.Steps.Clear();
        // Only the edit itself and what the build has of it.
        Assert.Equal([assembly], dropped.Files().Where(static file => !file.Key.StartsWith("bin", StringComparison.Ordinal)).Except(before).Select(static file => file.Key));

        foreach (var project in new[] { dropped, plain }) project.Edit(Compile(Method));
        Build(plain);
        Assert.Equal(0, ServedCompileComposition.Run(Arguments(dropped), new RecordingConsole(), new(new Free(), Read(dropped), _work)));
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
            Assert.Equal(0, ServedCompileComposition.Run(Arguments(project), new RecordingConsole(), new(guard, last, _work)));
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
    private static void Build(WatchedProject project)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().AddNetWasmCompilerCli(new RecordingConsole()).BuildServiceProvider();
        Assert.Equal(0, services.GetRequiredService<ICompilerCli>().Run(Arguments(project)));
    }

    private string Compile(string members) => _assets.CompileSource("App", $$"""
        namespace Watched;
        public static class Program
        {
            [System.Runtime.InteropServices.JavaScript.JSExport("run")]
            {{members}}
        }
        """);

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
