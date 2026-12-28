// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// A project as the builds of a `dotnet watch` leave it, whose development server is this test: App.dll in obj, the module in bin,
// and nwc processes that work in its folder.
internal sealed class WatchedProject : IDisposable
{
    private const string Host = "dotnet";
    // The identity of a compile ends each file it keeps. The facts end with three.
    private const int CompileId = 16;
    // Where the facts, in hexadecimal digits, have the fingerprint of the options: {"Options":"8F51AFD...
    private const int OptionsStart = 24, OptionsLength = 64;
    private static readonly string[] Identities = ["build", "module", "from"];
    // .NET takes a process's own limit for the memory of the machine. 256 GB, so that none is refused or ends for want of room beside other tests.
    private static readonly KeyValuePair<string, string> Room = new("DOTNET_GCHeapHardLimit", "0x4000000000");
    private static readonly string Nwc = Path.Combine(AppContext.BaseDirectory, "nwc.dll");
    private readonly TestAssets _assets;
    private readonly string _platform;
    private readonly bool _loads;

    public WatchedProject(TestAssets assets, string platform, bool loads, string folder)
    {
        (_assets, _platform, _loads) = (assets, platform, loads);
        Folder = Path.Combine(assets.Directory, folder);
        Directory.CreateDirectory(Path.Combine(Folder, "obj", "units"));
        Directory.CreateDirectory(Path.Combine(Folder, "bin"));
        File.WriteAllText(Path.Combine(Folder, "server.json"), $"{{\"pid\":{Environment.ProcessId}}}");
    }

    public static bool LimitsInheritedHandles
    {
        get
        {
            using var configuration = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(Nwc, ".runtimeconfig.json")));
            return configuration.RootElement.GetProperty("runtimeOptions").GetProperty("tfm").GetString() != "net10.0";
        }
    }

    public string Folder { get; }

    public string NotePath => Path.Combine(Folder, "obj", "loaded-compiler.json");

    // What the last build printed, or an edit after its answer.
    public string Said { get; private set; } = "";

    public LoadedCompilerNote? Loaded => RunningProcesses.Notes.Read(NotePath);

    // For a test that needs one: a machine that is short of memory has none, and nwc doesn't say so.
    public LoadedCompilerNote Needed => Loaded ?? throw new InvalidOperationException(Missing);

    // Why there may be none.
    public string Missing
    {
        get
        {
            var memory = new MachineMemoryReader().Read();
            var limit = Environment.GetEnvironmentVariable("DOTNET_GCHeapHardLimit") is { Length: > 0 } heap
                ? $"DOTNET_GCHeapHardLimit={heap}, which nwc has too" : "the tests' own limit, which nwc does not have";
            return $"No compiler is loaded for {Folder}: {(Loaded is { } loaded ? $"process {loaded.Process.Id} has ended" : "there is no loaded-compiler.json")}. " +
                $"This process sees {memory.Total >> 20} MB, of which {memory.Free >> 20} are free now, under {limit}. A loaded compiler needs {MemoryRoomChecker.LeastTotal >> 20} MB, " +
                $"and to start {MemoryRoomChecker.Ordinary + memory.LeastFree >> 20} of these free, or more if the project's last one or its edits held more. The last nwc said: {Said}";
        }
    }

    public bool Runs => Loaded is { } loaded && IsRunning(loaded.Process);

    public static bool IsRunning(RunningProcess process) => RunningProcesses.Reader.Read(process.Id)?.Is(process) == true;

    public void Edit(string assembly) => Copy(assembly, Path.Combine(Folder, "obj"));

    // An edit that no build has made, in a folder of its own.
    public string EditAlone(string assembly)
    {
        var name = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(EditFolder(name));
        Copy(assembly, EditFolder(name));
        return name;
    }

    public string EditFolder(string name) => Path.Combine(Folder, "obj", "edits", name);

    // With its symbols, if it has any.
    private static void Copy(string assembly, string folder)
    {
        foreach (var file in new[] { assembly, Path.ChangeExtension(assembly, ".pdb") }.Where(File.Exists)) File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), overwrite: true);
    }

    // One build's compile, by an nwc of its own.
    public void Build(params string[] more)
    {
        var (exitCode, output) = Run([.. Arguments, .. more, .. _loads ? Loading : []]);
        Said = output;
        Assert.True(exitCode == 0, output);
    }

    // An edit's compile by an nwc of its own, which hears the word once it has answered. Without a word its input ends.
    public (int ExitCode, string? Answer) CompileEdit(string name, string? word)
    {
        using var process = Start([.. Arguments, "-loadpatch+", $"-edit:{name}", .. Loading]);
        var error = process.StandardError.ReadToEndAsync();
        var answer = process.StandardOutput.ReadLine();
        try
        {
            if (word is not null) process.StandardInput.WriteLine(word);
            process.StandardInput.Close();
        }
        // It ended without an answer.
        catch (IOException) when (answer is null)
        {
        }
        var rest = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Said = rest;
        Assert.Equal("", error.Result);
        return (process.ExitCode, answer);
    }

    // The same request that nwc makes, whose answer tells who compiled.
    public LoadedCompilerAnswer? Ask(LoadedCompilerNote loaded) => Ask(loaded, Request(loaded));

    public static LoadedCompilerAnswer? Ask(LoadedCompilerNote loaded, LoadedCompilerRequest request) =>
        new LoadedCompilerCaller(new PipeConnector(), new MessageReader(), new MessageWriter(), new BuildVerdict(), TimeProvider.System)
            .Call(loaded, request, TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(120));

    // Null for none. One that ends says why.
    public static void AssertAnswer(LoadedCompilerAnswerKind? expected, LoadedCompilerAnswer? actual) =>
        Assert.True(actual?.Kind == expected, $"Expected {expected?.ToString() ?? "no answer"}, got {actual?.Kind.ToString() ?? "none"}: {string.Join(", ", actual?.Lines ?? [])}");

    public LoadedCompilerRequest Request(LoadedCompilerNote loaded)
    {
        var environment = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(static variable => (string)variable.Key, static variable => (string)variable.Value!);
        environment[Room.Key] = Room.Value;
        var versions = new LoadedCompilerVersionReader(environment,
            new CompilerProgramDescriber(), new CommandLineDescriber(), new EnvironmentDescriber(), new TextListDigester());
        return new LoadedCompilerRequest(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile)
        {
            Versions = versions.Read(new(loaded.Process.Program!, [Nwc], AppContext.BaseDirectory, WorkingFolders.NameOf(Folder)), NwcTestArguments.Read(CompileCliOptions.Names, Arguments)),
            WholeModule = true,
        };
    }

    public Process Start(string input, params string[] arguments)
    {
        var process = Start(arguments);
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        return process;
    }

    private Process Start(string[] arguments)
    {
        var start = new ProcessStartInfo(Host, [Nwc, .. arguments])
        {
            WorkingDirectory = Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment[Room.Key] = Room.Value;
        return Process.Start(start)!;
    }

    // Everything in the project's folder, byte for byte.
    // Without what a loaded compiler says it holds, which it measures again after each message.
    public Dictionary<string, string> Files() => Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories)
        .Where(static path => Path.GetFileName(path) != "loaded-compiler.memory")
        .ToDictionary(path => Path.GetRelativePath(Folder, path), static path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));

    // Waits until it has done what its last answer left: it reads no message before that, and closes on one that is none.
    public static void Settle(LoadedCompilerNote loaded)
    {
        using var client = new PipeConnector().Connect(loaded.Name, TimeSpan.FromSeconds(60))!;
        new MessageWriter().Write(client, [0], TimeSpan.FromSeconds(60));
        Assert.Equal(-1, client.ReadByte());
    }

    // What a build leaves, without the identities that differ with each compile.
    public Dictionary<string, string> Outputs() => WithoutIdentities("bin", "bin", static _ => 0);

    public Dictionary<string, string> EditOutputs(string name) => WithoutIdentities(Path.Combine("obj", "edits", name), Path.Combine("obj", "edits", name), static _ => 0);

    // What nwc keeps for the next edit, without those identities and the compile each file is of at its end. The units are left
    // out, which an edit does not write, and how long it took. So are the options in the facts, as they name the project's folder.
    // The identities are those of the last compile, whose outputs are in this folder.
    public Dictionary<string, string> Kept(string identified = "bin")
    {
        var kept = WithoutIdentities(Path.Combine("obj", "units", "netwasm-units"), identified, static name => name == "facts.bin" ? 3 * CompileId : CompileId);
        foreach (var name in kept.Keys.Where(static name => name is "last-inputs.txt" || name.StartsWith("units", StringComparison.Ordinal)).ToArray()) kept.Remove(name);
        kept["facts.bin"] = kept["facts.bin"].Remove(OptionsStart, OptionsLength);
        return kept;
    }

    // Names the files that differ.
    public static void AssertSame(Dictionary<string, string> expected, Dictionary<string, string> actual)
    {
        Assert.Equal(expected.Keys.Order(), actual.Keys.Order());
        Assert.Empty(expected.Where(file => actual[file.Key] != file.Value).Select(static file => file.Key));
    }

    // What the last build's record says of a build: the one it is, or the one its patch starts from.
    public string? Identity(string name)
    {
        using var state = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Folder, "bin", "app.wasm.hot-reload.json")));
        return state.RootElement.GetProperty(name).GetString();
    }

    private Dictionary<string, string> WithoutIdentities(string folder, string identified, Func<string, int> ending)
    {
        var identity = Path.Combine(Folder, identified, "app.wasm.hot-reload.json");
        using var state = JsonDocument.Parse(File.ReadAllBytes(identity));
        string[] identities = [.. Identities.Select(name => state.RootElement.GetProperty(name).GetString()).OfType<string>()];
        return Directory.EnumerateFiles(Path.Combine(Folder, folder)).ToDictionary(path => Path.GetFileName(path), path =>
        {
            var bytes = File.ReadAllBytes(path);
            var content = Convert.ToHexStringLower(bytes.AsSpan(0, Math.Max(0, bytes.Length - ending(Path.GetFileName(path)))));
            foreach (var id in identities)
                content = content.Replace(id, "", StringComparison.Ordinal).Replace(Convert.ToHexStringLower(Encoding.UTF8.GetBytes(id)), "", StringComparison.Ordinal);
            return content;
        });
    }

    public void Dispose()
    {
        if (Loaded is not { } loaded) return;
        new ProcessEnder(RunningProcesses.Reader).End(loaded.Process);
        RunningProcesses.Exits.Wait(loaded.Process, TimeSpan.FromSeconds(30));
        File.Delete(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + loaded.Name));
    }

    private (int ExitCode, string Output) Run(string[] arguments)
    {
        using var process = Start("", arguments);
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }

    // What makes a build start one.
    public static string[] Loading => ["-loadedcompiler:obj/loaded-compiler.json", "-loadedcompilerserver:server.json"];

    // Beside CoreLib, as the packages of a build.
    public string[] Packages { get; init; } = [];

    public string[] Arguments =>
    [
        "obj/App.dll", $"-r:{_assets.CoreLib}", "-target:library", $"-platform:{_platform}", "-optimize:O0", "-out:bin/app.wasm",
        "-interopmanifest:bin/interop.json", "-typesymbols:bin/app.wasm.type-symbols", "-methodsymbols:bin/app.wasm.method-symbols",
        "-intermediatedirectory:obj/units/", "-editfolder:obj/edits", "-compiledunits+", "-hotreloadassembly:App", "-jsexportboundary+",
        $"-wit:{Path.Combine(_assets.Root, "wit", "netwasm-platform-1.0.0")}", "-world:netwasm:platform@1.0.0/platform", "-nologo", .. Packages.Select(static package => $"-r:{package}"),
    ];
}
