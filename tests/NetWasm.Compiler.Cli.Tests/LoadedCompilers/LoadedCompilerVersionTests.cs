// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// What makes a loaded compiler another than the one an edit needs.
public sealed partial class LoadedCompilerVersionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("nwc-version-").FullName;
    private readonly string _program;

    public LoadedCompilerVersionTests()
    {
        _program = Path.Combine(_folder, "nwc");
        File.WriteAllText(_program, "one");
    }

    [Fact]
    public void TwoListsNeverGiveOneDigest()
    {
        var digests = new TextListDigester();

        Assert.Equal(digests.Digest(["ab", "c"]), digests.Digest(["ab", "c"]));
        Assert.NotEqual(digests.Digest(["ab", "c"]), digests.Digest(["a", "bc"]));
        Assert.NotEqual(digests.Digest(["a", ""]), digests.Digest(["a"]));
        Assert.Throws<ArgumentNullException>("texts", () => digests.Digest(null!));
    }

    [Fact]
    public void AnotherProgramIsAnotherCompiler()
    {
        var first = Compiler();
        Assert.Equal(first, Compiler());

        File.SetLastWriteTimeUtc(_program, new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var touched = Compiler();
        File.WriteAllText(_program, "other");

        Assert.Equal(4, new HashSet<string>([first, touched, Compiler(), Compiler("/elsewhere")]).Count);
    }

    [Theory]
    [InlineData("/tools/nwc.dll", true)]
    [InlineData("nwc", false)]
    public void ASmallProgramIsStartedThroughDotNet(string first, bool small)
    {
        var program = CompilerProgram.Started("/tools/program", first);

        Assert.Equal(("/tools/program", AppContext.BaseDirectory, Environment.CurrentDirectory), (program.Path, program.Folder, program.WorkingFolder));
        Assert.Equal(small ? [first] : [], program.Arguments);
    }

    // `dotnet nwc.dll`: its program is .NET's, which stays as it is when nwc is replaced.
    [Fact]
    public void AnAssemblyBesideASmallProgramCounts()
    {
        var alone = Compiler();
        var copy = Path.Combine(_folder, "nwc.dll");
        File.Copy(typeof(LoadedCompilerVersionTests).Assembly.Location, copy);
        var one = Compiler();
        File.SetLastWriteTimeUtc(copy, new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(one, Compiler());

        File.Copy(typeof(FactAttribute).Assembly.Location, copy, overwrite: true);
        var two = Compiler();

        Assert.Equal(3, new HashSet<string>([alone, one, two]).Count);
    }

    [Fact]
    public void ANativeLibraryIsKnownBySizeAndTime()
    {
        var image = File.ReadAllBytes(typeof(LoadedCompilerVersionTests).Assembly.Location);
        using (var pe = new PEReader(new MemoryStream(image, writable: false)))
        {
            // Without the entry for .NET's header, which is the directory's fifteenth, it is a native image.
            var directories = pe.PEHeaders.PEHeaderStartOffset + (pe.PEHeaders.PEHeader!.Magic == PEMagic.PE32Plus ? 112 : 96);
            image.AsSpan(directories + 14 * 8, 8).Clear();
        }
        var library = Path.Combine(_folder, "native.dll");
        File.WriteAllBytes(library, image);
        var one = Compiler();
        Assert.Equal(one, Compiler());
        File.SetLastWriteTimeUtc(library, new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.NotEqual(one, Compiler());
    }

    [Fact]
    public void AnotherOptionIsAnotherCommandLine()
    {
        var first = CommandLine("App.dll", "-out:app.wasm");

        Assert.Equal(first, CommandLine("App.dll", "-out:app.wasm", "-loadpatch+", "-loadedcompiler:note", "-loadedcompilerserver:server", "-edit:name", "-nologo"));
        // Of the build that ended one. The next loaded compiler serves the edits after it.
        Assert.Equal(first, CommandLine("App.dll", "-out:app.wasm", "-loadedcompilerended:note"));
        Assert.NotEqual(first, CommandLine("App.dll", "-out:app.wasm", "-editfolder:edits"));
        Assert.NotEqual(first, CommandLine("App.dll", "-out:other.wasm"));
        Assert.NotEqual(first, CommandLine("Other.dll", "-out:app.wasm"));
        Assert.NotEqual(first, CommandLine("App.dll", "-out:app.wasm", "-optimize:O2"));
    }

    // An update can replace them in place.
    [Fact]
    public void WasmToolsCountBySizeAndTime()
    {
        string Describe() => CommandLine("App.dll", $"-wasmtoolsmodule:{_program}", "-wasmtoolsnode:node");
        var first = Describe();
        Assert.Equal(first, Describe());

        File.WriteAllText(_program, "four");
        var longer = Describe();
        File.SetLastWriteTimeUtc(_program, new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var touched = Describe();
        File.Delete(_program);

        Assert.Equal(4, new HashSet<string>([first, longer, touched, Describe()]).Count);
    }

    // The compile itself says what is wrong with it.
    [Theory]
    [InlineData("-wasmtools")]
    [InlineData("-wasmtools:")]
    [InlineData("-wasmtools:\"\"")]
    [InlineData("-wasmtools:/nowhere/wasm-tools")]
    public void AToolThatIsNotThereIsAbsent(string option) =>
        Assert.Equal([option, "App.dll", "absent"], new CommandLineDescriber().Describe(Arguments(option, "App.dll")));

    [Theory]
    [InlineData("NETWASM_ANYTHING", true)]
    [InlineData("DOTNET_gcServer", true)]
    [InlineData("COMPlus_gcServer", true)]
    [InlineData("LC_ALL", true)]
    [InlineData("LANG", true)]
    [InlineData("TMPDIR", true)]
    [InlineData("XDG_DATA_HOME", true)]
    [InlineData("Path", true)]
    [InlineData("BINARYEN_CORES", true)]
    [InlineData("DOTNET_WATCH_ITERATION", false)]
    [InlineData("DOTNET_CLI_TELEMETRY_SESSIONID", false)]
    [InlineData("DOTNET_LAUNCH_PROFILE", false)]
    [InlineData("DOTNET_HOTRELOAD_NAMEDPIPE_NAME", false)]
    [InlineData("DOTNET_NUGET_SIGNATURE_VERIFICATION", false)]
    [InlineData("SHLVL", false)]
    public void AVariableThatIsReadCounts(string name, bool counts)
    {
        var environments = new EnvironmentDescriber();
        string[] Describe(string value) => [.. environments.Describe(new Dictionary<string, string> { ["B"] = "b", [name] = value })];

        Assert.Equal(counts ? [name, "1"] : [], Describe("1"));
        Assert.Equal(!counts, Describe("1").SequenceEqual(Describe("2")));
        Assert.Throws<ArgumentNullException>("variables", () => environments.Describe(null!));
    }

    // An edit without a build starts nwc with these variables and no others.
    [Fact]
    public void EachVariableThatIsReadIsInTheList()
    {
        // The first gives them all to the list. The second reads what the build tools ask for, not nwc.
        string[] byAnotherName = ["LoadedCompilerServiceCollectionExtensions.cs", "SystemHostEnvironmentVariableReader.cs"];
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NetWasm.slnx"))) root = root.Parent!;
        var reads = Directory.GetDirectories(Path.Combine(root.FullName, "src")).Where(static folder => Path.GetFileName(folder) is var name
                && (name == "NetWasm.Toolchain" || (name.StartsWith("NetWasm.Compiler", StringComparison.Ordinal) && name != "NetWasm.Compiler.Tasks")))
            .SelectMany(static folder => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            .Where(static file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .SelectMany(file => VariableRead().Matches(File.ReadAllText(file)).Select(read => (File: Path.GetFileName(file), Name: read.Groups["name"].Value))).ToList();

        Assert.True(reads.Count >= 5, "The reads were not found.");
        Assert.Empty(reads.Where(static read => read.Name.Length == 0).Select(static read => read.File).Except(byAnotherName));
        Assert.Empty(reads.Where(static read => read.Name.Length > 0 && !new EnvironmentDescriber().Describe(new Dictionary<string, string> { [read.Name] = "" }).Any()).Select(static read => read.Name));
    }

    [GeneratedRegex("""GetEnvironmentVariables?\((?:"(?<name>\w+)")?""")]
    private static partial Regex VariableRead();

    [Fact]
    public void TheOrderOfTheVariablesDoesNotCount() => Assert.Equal(["HOME", "h", "LANG", "l"],
        new EnvironmentDescriber().Describe(new Dictionary<string, string> { ["LANG"] = "l", ["HOME"] = "h" }));

    [Fact]
    public void ReadsAllThree()
    {
        var arguments = Arguments("App.dll");
        var first = Reader(new() { ["LANG"] = "C" }).Read(Program(), arguments);

        Assert.Equal(first, Reader(new() { ["LANG"] = "C" }).Read(Program(), arguments));
        Assert.NotEqual(first.Environment, Reader(new() { ["LANG"] = "de" }).Read(Program(), arguments).Environment);
        Assert.NotEqual(first.CommandLine, Reader([]).Read(Program(), Arguments("Other.dll")).CommandLine);
        Assert.Equal(first.Compiler, Compiler());
        Assert.Throws<ArgumentNullException>("program", () => Reader([]).Read(null!, arguments));
        Assert.Throws<ArgumentNullException>("arguments", () => Reader([]).Read(Program(), null!));
        Assert.Throws<ArgumentNullException>("arguments", () => new CommandLineDescriber().Describe(null!));
        Assert.Throws<ArgumentNullException>("program", () => new CompilerProgramDescriber().Describe(null!));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (programs, commandLines) = (new CompilerProgramDescriber(), new CommandLineDescriber());
        var (environments, digests, none) = (new EnvironmentDescriber(), new TextListDigester(), new Dictionary<string, string>());
        Assert.Throws<ArgumentNullException>("environment", () => new LoadedCompilerVersionReader(null!, programs, commandLines, environments, digests));
        Assert.Throws<ArgumentNullException>("programs", () => new LoadedCompilerVersionReader(none, null!, commandLines, environments, digests));
        Assert.Throws<ArgumentNullException>("commandLines", () => new LoadedCompilerVersionReader(none, programs, null!, environments, digests));
        Assert.Throws<ArgumentNullException>("environments", () => new LoadedCompilerVersionReader(none, programs, commandLines, null!, digests));
        Assert.Throws<ArgumentNullException>("digests", () => new LoadedCompilerVersionReader(none, programs, commandLines, environments, null!));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private CompilerProgram Program(string folder = "/project") => new(_program, ["nwc.dll"], _folder, folder);

    private string Compiler(string folder = "/project") => new TextListDigester().Digest(new CompilerProgramDescriber().Describe(Program(folder)));

    private static string CommandLine(params string[] arguments) => new TextListDigester().Digest(new CommandLineDescriber().Describe(Arguments(arguments)));

    private static LoadedCompilerVersionReader Reader(Dictionary<string, string> environment) =>
        new(environment, new CompilerProgramDescriber(), new CommandLineDescriber(), new EnvironmentDescriber(), new TextListDigester());

    private static NwcArguments Arguments(params string[] arguments) => NwcTestArguments.Read(CompileCliOptions.Names, arguments);
}
