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
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Hosting;

/// <summary>The program itself, with the C# compiler of a build that it does not bring.</summary>
public sealed class ProgramTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);
    private static readonly string BuildFolder = Path.GetFullPath(Path.Combine(TestFolder.CompilerFolder, "../.."));

    private readonly TestFolder _folder = new();
    private readonly string _edits;

    public ProgramTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has other rules for the build's note.");
        _edits = Path.Combine(_folder.Root, "edits");
        // As the build makes it.
        if (!OperatingSystem.IsWindows()) Directory.CreateDirectory(_edits, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Save("one");
        File.SetLastWriteTimeUtc(Path.Combine(_folder.Root, "a.cs"), DateTime.UtcNow.AddMinutes(-1));
        var arguments = _folder.Arguments("a.cs");
        var (ok, output) = _folder.Compile(arguments);
        Assert.True(ok, output);
        // There is no such nwc.
        var note = new SessionNote(new("", ImmutableDictionary<string, FileState>.Empty, "App", new("/none/nwc", [], _folder.Root, ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", "")),
            TestFolder.CompilerFolder, BuildFolder, [.. arguments], _folder.Root, Convert.ToHexStringLower(SHA256.HashData(_folder.Output("App.dll"))), DateTime.UtcNow, Path.Combine(_folder.Root, "out", "App.dll"), null, ImmutableDictionary<string, FileState>.Empty, ImmutableDictionary<string, FileState>.Empty)
        { Program = SessionNote.ThisProgram };
        var path = Path.Combine(_edits, SessionNoteReader.FileName);
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(note, SessionNoteJsonContext.Default.SessionNote));
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    public void Dispose() => _folder.Dispose();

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
            Assert.Equal("Ready", (await Heard()).Kind);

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

    // The same in this process, where many threads write to both streams at once.
    [Fact]
    public async Task EndsWithItsInput()
    {
        var (input, output, error) = (Console.In, Console.Out, Console.Error);
        try
        {
            using var said = new Talking("load\n"u8.ToArray());
            using var heard = new MemoryStream();

            var ended = new List<int>();
            Assert.Equal(0, await Program.MainAsync([_edits], said, heard, ended.Add).WaitAsync(Limit, TestContext.Current.CancellationToken));
            Assert.Equal([0], ended);

            var lines = File.ReadAllLines(Path.Combine(_edits, LogWriter.FileName));
            Assert.All(lines, static line => Assert.Contains(line, (string[])[Talking.Said, Talking.SaidToError]));
            Assert.Equal((4 * Talking.Lines, 4 * Talking.Lines), (lines.Count(static line => line == Talking.Said), lines.Count(static line => line == Talking.SaidToError)));
        }
        finally
        {
            Console.SetIn(input);
            Console.SetOut(output);
            Console.SetError(error);
        }
    }

    // The generator never returns, and has a thread that would keep a process running.
    [Fact]
    public async Task EndsWithTheServerWhateverStillRuns()
    {
        var sign = Path.Combine(_folder.Root, "sign");
        _folder.WriteLibrary("g/Generator.dll", $$"""
            using System.IO;
            using System.Threading;
            using Microsoft.CodeAnalysis;
            [Generator] public sealed class Endless : IIncrementalGenerator
            {
                public void Initialize(IncrementalGeneratorInitializationContext context)
                {
                    new Thread(static () => Thread.Sleep(Timeout.Infinite)).Start();
                    File.WriteAllText({{JsonSerializer.Serialize(sign)}}, "");
                    while (true) Thread.Sleep(10);
                }
            }
            """);
        var path = Path.Combine(_edits, SessionNoteReader.FileName);
        var note = JsonSerializer.Deserialize(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken), SessionNoteJsonContext.Default.SessionNote)!;
        await File.WriteAllBytesAsync(path, JsonSerializer.SerializeToUtf8Bytes(note with { CompilerArguments = [.. note.CompilerArguments, "/analyzer:g/Generator.dll"] }, SessionNoteJsonContext.Default.SessionNote),
            TestContext.Current.CancellationToken);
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
        var notes = new SessionNoteReader(_edits, new Files());
        var note = new SessionNote(null!, "", "", [], "", "", default, "", null, [], []);
        Assert.Throws<ArgumentNullException>("notes", () => HostComposition.Create(null!, note, Stream.Null, Stream.Null, TextWriter.Null));
        Assert.Throws<ArgumentNullException>("first", () => HostComposition.Create(notes, null!, Stream.Null, Stream.Null, TextWriter.Null));
        Assert.Throws<ArgumentNullException>("input", () => HostComposition.Create(notes, note, null!, Stream.Null, TextWriter.Null));
        Assert.Throws<ArgumentNullException>("output", () => HostComposition.Create(notes, note, Stream.Null, null!, TextWriter.Null));
        Assert.Throws<ArgumentNullException>("log", () => HostComposition.Create(notes, note, Stream.Null, Stream.Null, null!));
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

    // As generators, analyzers and tasks may.
    private sealed class Talking(byte[] bytes) : MemoryStream(bytes)
    {
        public const int Lines = 500;
        public static readonly string Said = new('o', 60), SaidToError = new('e', 90);
        private bool _hasTalked;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_hasTalked) Parallel.For(0, 8, new() { MaxDegreeOfParallelism = 8 }, static thread =>
            {
                for (var i = 0; i < Lines; i++) (thread % 2 == 0 ? Console.Out : Console.Error).WriteLine(thread % 2 == 0 ? Said : SaidToError);
            });
            _hasTalked = true;
            return base.ReadAsync(buffer, cancellationToken);
        }
    }

    private sealed class Files : IOwnFileReader
    {
        public OwnFile? Read(string path, int longest) => null;
    }
}
