// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Environments;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;
using NetWasm.TestInfrastructure;

namespace NetWasm.FastEdits.Tests.Hosting;

/// <summary>The program itself, with the C# compiler of a build that it does not bring.</summary>
public sealed class ProgramTests : IDisposable, IEditProcessEnder
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);
    private static readonly string BuildFolder = Path.GetFullPath(Path.Combine(TestFolder.CompilerFolder, "../.."));

    private readonly TestFolder _folder = new();
    private readonly string _edits;

    public ProgramTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has other rules for the build's note.");
        _edits = Path.Combine(_folder.Root, "edits");
        Save("one");
        File.SetLastWriteTimeUtc(Path.Combine(_folder.Root, "a.cs"), DateTime.UtcNow.AddMinutes(-1));
        var arguments = _folder.Arguments("a.cs");
        var (ok, output) = _folder.Compile(arguments);
        Assert.True(ok, output);
        // There is no such nwc.
        var note = new SessionNote("one", new("", ImmutableDictionary<string, FileState>.Empty, "App", new("/none/nwc", [], _folder.Root, ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", "")),
            TestFolder.CompilerFolder, BuildFolder, [.. arguments], _folder.Root, Convert.ToHexStringLower(SHA256.HashData(_folder.Output("App.dll"))), DateTime.UtcNow, Path.Combine(_folder.Root, "out", "App.dll"), null, new EnvironmentNoter(new EnvironmentDescriber()).Note(), [], _folder.Root, ImmutableDictionary<string, FileState>.Empty, ImmutableDictionary<string, FileState>.Empty)
        { Program = SessionNote.ThisProgram };
        var locks = new FileLocker(new FileLockFactory(), TimeProvider.System);
        var identity = new BuildStarter(locks, this, new EditFolderCleaner()).Start(_edits, Path.Combine(_folder.Root, "App.wasm"));
        new BuildEnder(locks).End(_edits, note with { Identity = identity });
    }

    public void Dispose() => _folder.Dispose();

    void IEditProcessEnder.End(string folder) => Assert.Fail("Nothing holds the lock.");

    // In one step: the program looks at a young file by itself, and one that is still empty is another edit.
    private void Save(string text) => File.Move(
        _folder.Write("a.cs.new", $"public static class C {{ public static string M() => {text}; }}".Replace("one", "\"one\"", StringComparison.Ordinal)),
        Path.Combine(_folder.Root, "a.cs"), overwrite: true);

    // As the development server starts it.
    private Process Start() => Process.Start(new ProcessStartInfo("dotnet",
        ["exec", "--fx-version", Path.GetFileName(Path.TrimEndingDirectorySeparator(RuntimeEnvironment.GetRuntimeDirectory())), "--runtimeconfig", Path.Combine(TestFolder.CompilerFolder, "csc.runtimeconfig.json"), typeof(Program).Assembly.Location, _edits])
    { RedirectStandardInput = true, RedirectStandardOutput = true })!;

    [Fact]
    public async Task HoldsAnEditWithAnErrorAndLeavesWhatFailsToABuild()
    {
        using var process = Start();
        try
        {
            await process.StandardInput.WriteAsync("load\n");
            await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Loading", (await Heard()).Kind);
            Assert.Equal("Ready", (await Heard()).Kind);
            // By this a build finds it.
            var noted = JsonSerializer.Deserialize(await File.ReadAllBytesAsync(Path.Combine(_edits, EditProcessNames.Note), TestContext.Current.CancellationToken), SessionNoteJsonContext.Default.RunningProcess)!;
            Assert.Equal(process.Id, noted.Id);
            if (!OperatingSystem.IsWindows()) Assert.True(RunningProcesses.Reader.Read(process.Id)!.Is(noted));

            Save("nothing");
            await process.StandardInput.WriteAsync("changed\n");
            await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);
            var held = await Heard();
            Assert.Equal("Edit", held.Kind);
            Assert.Contains("a.cs(1,53): error CS0103", held.Line, StringComparison.Ordinal);

            Save("\"two\"");
            await process.StandardInput.WriteAsync("changed\n");
            await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);
            var failed = await Heard();
            // It had seen the save before by itself, and this answers the word of it.
            if (failed == ("Edit", "")) failed = await Heard();
            Assert.True(failed.Kind == "Failed", $"{failed.Kind}: {failed.Line}");
            Assert.Contains("/none/nwc", await File.ReadAllTextAsync(Path.Combine(_edits, LogWriter.FileName), TestContext.Current.CancellationToken), StringComparison.Ordinal);

            process.StandardInput.Close();
            await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken);
            Assert.Equal(0, process.ExitCode);
            // For the next nwc that asks whether both have room.
            Assert.True(new LastMemoryReader().Read(Path.Combine(_edits, EditProcessNames.Note))?.Held > 0);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }

        async Task<(string Kind, string Line)> Heard()
        {
            var line = await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit, TestContext.Current.CancellationToken);
            Assert.True(line is not null, "The process ended.");
            var answer = JsonElement.Parse(line);
            return (answer.GetProperty("kind").GetString()!, string.Join('\n', answer.GetProperty("lines").EnumerateArray().Select(static one => one.GetString())));
        }
    }

    // The project has it in its next build.
    private async Task AddGenerator(string code)
    {
        _folder.WriteLibrary("g/Generator.dll", $$"""
            using System.Diagnostics;
            using System.IO;
            using System.Threading;
            using Microsoft.CodeAnalysis;
            [Generator] public sealed class Generator : IIncrementalGenerator
            {
                public void Initialize(IncrementalGeneratorInitializationContext context)
                {
                    {{code}}
                }
            }
            """);
        var path = Path.Combine(_edits, SessionNoteReader.FileName);
        var note = JsonSerializer.Deserialize(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken), SessionNoteJsonContext.Default.SessionNote)!;
        await File.WriteAllBytesAsync(path, JsonSerializer.SerializeToUtf8Bytes(note with { CompilerArguments = [.. note.CompilerArguments, "/analyzer:g/Generator.dll"] }, SessionNoteJsonContext.Default.SessionNote),
            TestContext.Current.CancellationToken);
    }

    // Only code of this process can be kept from its output. The server takes such a line for no answer.
    [Fact]
    public async Task WhatAnotherProgramWritesIsALineOfItsOwn()
    {
        await AddGenerator("""using (var program = Process.Start(new ProcessStartInfo("echo", "of another program") { UseShellExecute = false })) program.WaitForExit();""");
        using var process = Start();
        try
        {
            await process.StandardInput.WriteAsync("load\n");
            await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Equal("Loading", await HeardAsync());
            Assert.Equal("of another program", await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit, TestContext.Current.CancellationToken));
            Assert.Equal("Ready", await HeardAsync());
        }
        finally
        {
            process.Kill(entireProcessTree: true);
        }

        async Task<string?> HeardAsync() =>
            JsonElement.Parse((await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit, TestContext.Current.CancellationToken))!).GetProperty("kind").GetString();
    }

    // The server cannot tell why a process ended. It would start the same one again.
    [Theory]
    [InlineData(true, "Off", false, "restart dotnet watch")]
    [InlineData(false, "Build", true, "left nothing")]
    public async Task SaysWhyTheFirstBuildCannotBeRead(bool isThere, string kind, bool needsBuild, string reason)
    {
        var path = Path.Combine(_edits, SessionNoteReader.FileName);
        // The file keeps its rights, without which nobody reads it.
        File.Copy(path, path + ".kept");
        if (isThere) await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).Replace(SessionNote.ThisProgram.ToString(), Guid.NewGuid().ToString(), StringComparison.Ordinal), TestContext.Current.CancellationToken);
        else File.Delete(path);
        using var process = Start();
        try
        {
            var answer = await LoadAsync();
            Assert.Equal((kind, needsBuild), (answer.GetProperty("kind").GetString(), answer.GetProperty("needsBuild").GetBoolean()));
            Assert.Contains(reason, Assert.Single(answer.GetProperty("lines").EnumerateArray()).GetString(), StringComparison.Ordinal);

            // The next build is one that it can read.
            File.Move(path + ".kept", path, overwrite: true);
            Assert.Equal("Ready", (await LoadAsync()).GetProperty("kind").GetString());
        }
        finally
        {
            process.Kill(entireProcessTree: true);
        }

        async Task<JsonElement> LoadAsync()
        {
            await process.StandardInput.WriteAsync("load\n");
            await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Loading", (await HeardAsync()).GetProperty("kind").GetString());
            return await HeardAsync();
        }

        async Task<JsonElement> HeardAsync()
        {
            var line = await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit, TestContext.Current.CancellationToken);
            Assert.True(line is not null, "The process ended.");
            return JsonElement.Parse(line);
        }
    }

    // The generator never returns, and has a thread that would keep a process running.
    [Fact]
    public async Task EndsWithTheServerWhateverStillRuns()
    {
        var sign = Path.Combine(_folder.Root, "sign");
        await AddGenerator($"""
            new Thread(static () => Thread.Sleep(Timeout.Infinite)).Start();
            File.WriteAllText({JsonSerializer.Serialize(sign)}, "");
            while (true) Thread.Sleep(10);
            """);
        using var process = Start();
        try
        {
            await process.StandardInput.WriteAsync("load\n");
            await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);
            for (var waiting = Stopwatch.StartNew(); !File.Exists(sign); await Task.Delay(20, TestContext.Current.CancellationToken)) Assert.True(waiting.Elapsed < Limit && !process.HasExited);

            process.StandardInput.Close();

            await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken);
            Assert.Equal(0, process.ExitCode);
            Assert.StartsWith("The server ended", await File.ReadAllTextAsync(Path.Combine(_edits, LogWriter.FileName), TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    [Fact]
    public async Task NeedsTheFolder() => Assert.Equal(2, await Program.Main([]));

    [Fact]
    public void TheCompositionNeedsItsInputs()
    {
        var note = new SessionNote("one", null!, "", "", [], "", "", default, "", null, null!, ["/app"], "", [], []);
        Assert.Throws<ArgumentNullException>("first", () => HostComposition.Create(null!, new ServerWriter(Stream.Null)));
        Assert.Throws<ArgumentNullException>("server", () => HostComposition.Create(note, null!));
        Assert.Throws<ArgumentNullException>("first", () => new SessionComposer(new ServerWriter(Stream.Null)).Compose(null!));
    }

    [Fact]
    public void FindsOnlyWhatABuildBrings()
    {
        var resolver = new BuildAssemblyResolver(TestFolder.CompilerFolder, BuildFolder);

        Assert.Equal(Path.Combine(TestFolder.CompilerFolder, "Microsoft.CodeAnalysis.CSharp.dll"), resolver.Find(new("Microsoft.CodeAnalysis.CSharp")));
        Assert.Equal(Path.Combine(TestFolder.CompilerFolder, "de", "Microsoft.CodeAnalysis.resources.dll"), resolver.Find(new("Microsoft.CodeAnalysis.resources, Culture=de")));
        Assert.Equal(Path.Combine(BuildFolder, "Microsoft.Build.Framework.dll"), resolver.Find(new("Microsoft.Build.Framework")));
        Assert.Equal(Path.Combine(BuildFolder, "Microsoft.NET.StringTools.dll"), resolver.Find(new("Microsoft.NET.StringTools")));
        // It is there, but a compiler does not have it.
        Assert.True(File.Exists(Path.Combine(TestFolder.CompilerFolder, "VBCSCompiler.dll")));
        Assert.Null(resolver.Find(new("VBCSCompiler")));
        Assert.True(File.Exists(Path.Combine(BuildFolder, "Newtonsoft.Json.dll")));
        Assert.Null(resolver.Find(new("Newtonsoft.Json")));
        Assert.Null(new BuildAssemblyResolver("/none", "/none").Find(new("Microsoft.CodeAnalysis")));
        Assert.Null(resolver.Find(new()));
        Assert.Null(resolver.Load(AssemblyLoadContext.Default, new("Newtonsoft.Json")));
        var context = new AssemblyLoadContext("one", isCollectible: true);
        Assert.Equal("Microsoft.Build.Framework", resolver.Load(context, new AssemblyName("Microsoft.Build.Framework"))!.GetName().Name);
        context.Unload();
        Assert.Throws<ArgumentNullException>("name", () => resolver.Find(null!));
        Assert.Throws<ArgumentNullException>("context", () => resolver.Load(null!, new("one")));
    }

    // Everything that the libraries refer to is there as well, or comes with .NET.
    [Fact]
    public void FindsWhatItsLibrariesNeed()
    {
        var resolver = new BuildAssemblyResolver(TestFolder.CompilerFolder, BuildFolder);
        var framework = RuntimeEnvironment.GetRuntimeDirectory();

        foreach (var name in (string[])["Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp", "Microsoft.Build.Framework", "Microsoft.Build.Utilities.Core", "Microsoft.NET.StringTools"])
        {
            using var file = new PEReader(File.OpenRead(resolver.Find(new(name))!));
            var metadata = file.GetMetadataReader();
            Assert.All(metadata.AssemblyReferences.Select(reference => metadata.GetAssemblyReference(reference).GetAssemblyName()),
                needed => Assert.True(resolver.Find(new(needed.Name!)) is not null || File.Exists(Path.Combine(framework, needed.Name + ".dll")), $"{name} needs {needed}."));
        }
    }

    [Fact]
    public void ALogStartsAnewAtItsLongest()
    {
        var path = _folder.Write("edits/" + LogWriter.FileName, "of an earlier process");
        using (var log = new LogWriter(_edits, longest: 10))
        {
            log.Write("12345\u00fc");
            log.Write('8');
            log.Write(['x', '9', 'x'], 1, 1);
            log.Write((string?)null);
            Assert.Equal("12345\u00fc89", File.ReadAllText(path));
            log.Write("ab");
            Assert.Equal("ab", File.ReadAllText(path));
            log.Write("0123456789abc");
            Assert.Equal("0123456789", File.ReadAllText(path));
        }
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }
}
