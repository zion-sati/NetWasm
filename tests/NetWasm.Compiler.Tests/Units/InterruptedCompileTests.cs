// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Security.Cryptography;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Units;

// A compile keeps what the next one starts from in many files. Whatever stops it between two of them, and whatever the disk or
// another build makes of them, the next compile gives the program its sources say, never the code of other sources.
public sealed class InterruptedCompileTests
{
    private const string Before = """
        public static class EntryPoint
        {
            public static int Run(int input) => Scale(input) + Sum(input) + Label(input).Length + 7;

            private static int Scale(int value) => value * 2;

            private static int Sum(int value) => value + 1;

            private static string Label(int value) => value > 3 ? "abc" : "first";
        }
        """;

    // An edit the early cutoff serves, and one that is laid out again: a method that compiles in the program before it too, and one
    // that does not. The object of the struct is what a hot-reload build, too, compiles whole; it serves an added class.
    private static readonly string NumberEdit = Before.Replace("value * 2", "value * 3", StringComparison.Ordinal);
    private static readonly string TypeEdit = NumberEdit.Replace("value + 1;", "((Added)(object)new Added(value)).Area();", StringComparison.Ordinal) +
        "\npublic readonly struct Added(int side) { public int Area() => side * side; }\n";

    private static readonly string ClassEdit = NumberEdit.Replace("value + 1;", "new Added(value).Area();", StringComparison.Ordinal) +
        "\npublic sealed class Added(int side) { public int Area() => side * side; }\n";

    // An edit elsewhere, whose compile reads no other method again.
    private static readonly string StringEdit = Before.Replace("first", "second", StringComparison.Ordinal);

    public enum Edit
    {
        Served,
        Full,
        InPlace,
        ServedClass,
    }

    public enum Interruption
    {
        FullDisk,
        SecondBuild,
    }

    // A stopped compile leaves what is there before one of its operations. A compile without facts starts from the units alone, so
    // the states between that have the same units are one.
    [Theory]
    [InlineData(Edit.Served)]
    [InlineData(Edit.Full)]
    [InlineData(Edit.InPlace)]
    [InlineData(Edit.ServedClass)]
    public void ACompileStoppedAtAnyWriteLeavesNoOldCode(Edit edit)
    {
        using var builds = new Builds(edit is Edit.InPlace or Edit.ServedClass);
        var after = edit switch { Edit.Served => NumberEdit, Edit.ServedClass => ClassEdit, _ => TypeEdit };
        var expected = Expected(builds, [Before, StringEdit, after, after.Replace("+ 7", "+ 9", StringComparison.Ordinal)], [Before], [Before, after]);
        builds.Restore([]);
        builds.Compile(Before);
        var states = new List<(string Next, Dictionary<string, byte[]> Files)>();
        builds.Compile(after, new WatchedFiles(operation => states.Add((operation, builds.Kept()))));

        // The facts are removed before anything else is written, and written after everything else.
        Assert.Equal("delete facts.bin", states[0].Next);
        Assert.Equal("write facts.bin", states[^1].Next);
        Assert.All(states[1..], state => Assert.False(state.Files.ContainsKey("facts.bin"), state.Next));
        // An edit leaves what it did not change, and a full compile writes everything. An added class has a name.
        string[] unchanged = edit switch
        {
            Edit.Served => ["stamp functions.bin", "stamp plans.bin", "stamp type-symbols.bin"],
            Edit.ServedClass => ["stamp functions.bin", "stamp plans.bin"],
            _ => [],
        };
        Assert.Equal(unchanged, states.Select(static state => state.Next).Where(static next => next.StartsWith("stamp", StringComparison.Ordinal)));
        // The manifest and its segment for a compile that is laid out, the inputs, the five files of the compile, and the facts.
        Assert.InRange(states.Count, edit is Edit.Served or Edit.ServedClass ? 8 : 10, 20);
        foreach (var (next, files) in states[1..].DistinctBy(static state => string.Join(' ', state.Files
            .Where(static file => file.Key.StartsWith("units", StringComparison.Ordinal))
            .OrderBy(static file => file.Key, StringComparer.Ordinal)
            .Select(static file => $"{file.Key} {Convert.ToHexString(SHA256.HashData(file.Value))}"))))
        {
            AssertNext(builds, files, expected, $"{edit}, killed before {next}");
        }
    }

    // The disk is full from one of the first writes on, or one near the end, or another build runs there.
    [Theory]
    [InlineData(Edit.Served, Interruption.FullDisk)]
    [InlineData(Edit.Full, Interruption.FullDisk)]
    [InlineData(Edit.Served, Interruption.SecondBuild)]
    [InlineData(Edit.Full, Interruption.SecondBuild)]
    public void AFullDiskAndASecondBuildLeaveNoOldCode(Edit edit, Interruption interruption)
    {
        using var builds = new Builds(hotReload: false);
        var after = edit == Edit.Served ? NumberEdit : TypeEdit;
        var other = Before.Replace("+ 7", "+ 8", StringComparison.Ordinal);
        var expected = Expected(builds, [Before, after]);
        builds.Restore([]);
        builds.Compile(Before);
        var kept = builds.Kept();
        foreach (var at in new[] { 0, 1, 3, 6 })
        {
            builds.Restore(kept);
            var (operations, interrupted) = (0, false);
            // A build whose inputs or units find no room fails or warns; either way the next one starts from what is left.
            var failure = Record.Exception(() => builds.Compile(after, new WatchedFiles(operation =>
            {
                if (operations++ < at) return;
                // A full disk takes no more, and still gives up what it has.
                if (interruption == Interruption.FullDisk)
                {
                    if (operation.StartsWith("write", StringComparison.Ordinal)) throw new IOException("No space left on device");
                    return;
                }
                if (interrupted) return;
                interrupted = true;
                builds.Compile(other);
            })));
            Assert.True(failure is null || (interruption == Interruption.FullDisk && failure is IOException), $"{failure}");
            AssertNext(builds, builds.Kept(), expected, $"{edit}, {interruption} at operation {at}");
        }
    }

    // The units are written first, the inputs after them and the compile last. Where the disk kept only the first of these of a
    // compile, the next one takes no method it does not read from them, and does not find that nothing changed.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnitsOfALaterCompileStandForNoMethod(bool withInputs)
    {
        using var builds = new Builds(hotReload: false);
        var expected = Expected(builds, [Before, StringEdit, TypeEdit]);
        builds.Restore([]);
        builds.Compile(Before);
        var kept = builds.Kept();
        builds.Compile(TypeEdit);
        foreach (var name in kept.Keys.Where(static name => name.StartsWith("units", StringComparison.Ordinal)).ToArray()) kept.Remove(name);
        foreach (var (name, bytes) in builds.Kept())
        {
            if (name.StartsWith("units", StringComparison.Ordinal) || (withInputs && name == "inputs.bin")) kept[name] = bytes;
        }

        AssertNext(builds, kept, expected, withInputs ? "the units and inputs of a later compile" : "the units of a later compile");

        builds.Restore(kept);
        builds.Compile(StringEdit);
        Assert.Equal(!withInputs, builds.Report().Contains("analysis: from the last compile's program", StringComparison.Ordinal));
        builds.Restore(kept);
        builds.Compile(TypeEdit);
        // With its inputs nothing seems to have changed, but the compile that was kept is not theirs.
        if (withInputs) Assert.Contains("the inputs are not those of the compile that was kept", builds.Report(), StringComparison.Ordinal);
        Assert.DoesNotContain("early cutoff: yes", builds.Report(), StringComparison.Ordinal);
    }

    // After a loss of power the disk may hold a file of the compile before beside files written after it.
    [Theory]
    [InlineData(Edit.Served)]
    [InlineData(Edit.Full)]
    public void FilesOfTwoCompilesAreNotReadAsOne(Edit edit)
    {
        using var builds = new Builds(hotReload: false);
        var after = edit == Edit.Served ? NumberEdit : TypeEdit;
        // An edit the next compile serves, and one it analyzes from the kept program.
        var expected = Expected(builds, [Before, after, after.Replace("+ 7", "+ 9", StringComparison.Ordinal), after.Replace("first", "second", StringComparison.Ordinal)]);
        builds.Restore([]);
        builds.Compile(Before);
        var before = builds.Kept();
        builds.Compile(after);
        var kept = builds.Kept();

        foreach (var name in kept.Keys.Union(before.Keys).Where(static name => !name.EndsWith(".txt", StringComparison.Ordinal)))
        {
            var mixed = kept.Where(file => file.Key != name).ToDictionary();
            if (before.TryGetValue(name, out var old)) mixed[name] = old;
            AssertNext(builds, mixed, expected, $"{edit}, {name} of the compile before");
        }
    }

    // The programs each source may give: a clean build's and, in a hot-reload build, what those edits one after another make of the
    // running program.
    private static Dictionary<string, HashSet<byte[]>> Expected(Builds builds, string[] sources, params string[][] edited) =>
        sources.ToDictionary(static source => source, source => builds.Expected(source, edited));

    private static void AssertNext(Builds builds, Dictionary<string, byte[]> left, Dictionary<string, HashSet<byte[]>> expected, string state)
    {
        foreach (var (source, programs) in expected)
        {
            builds.Restore(left);
            Assert.True(programs.Contains(builds.Compile(source)), $"{state}: the next compile gives a program of other sources than {source}\n{builds.Report()}");
        }
    }

    private sealed class Builds(bool hotReload) : IDisposable
    {
        private readonly TestAssets _assets = TestAssets.Create();
        private readonly Dictionary<string, byte[]> _assemblies = [];

        private string Output => Path.Combine(_assets.Directory, "obj");

        private string Units => UnitStoreFiles.Directory(Output);

        public Dictionary<string, byte[]> Kept() =>
            Directory.GetFiles(Units).ToDictionary(static path => Path.GetFileName(path), File.ReadAllBytes);

        public void Restore(Dictionary<string, byte[]> files)
        {
            if (Directory.Exists(Units)) Directory.Delete(Units, recursive: true);
            Directory.CreateDirectory(Units);
            foreach (var (name, bytes) in files) File.WriteAllBytes(Path.Combine(Units, name), bytes);
        }

        public string Report() => File.ReadAllText(Path.Combine(Units, "last-inputs.txt"));

        public HashSet<byte[]> Expected(string source, params string[][] edited)
        {
            var programs = new HashSet<byte[]>(Bytes.Instance);
            foreach (var edits in hotReload ? [[], .. edited] : (string[][])[[]])
            {
                Restore([]);
                foreach (var edit in edits) Compile(edit);
                programs.Add(Compile(source));
            }
            return programs;
        }

        public byte[] Compile(string source, WatchedFiles? files = null)
        {
            if (!_assemblies.TryGetValue(source, out var assembly))
            {
                assembly = File.ReadAllBytes(_assets.CompileSource("Source", source));
                _assemblies.Add(source, assembly);
            }
            // A new file, as a build writes it: another compile may still read the last one.
            var input = Path.Combine(_assets.Directory, "Interrupted.dll");
            File.Delete(input);
            File.WriteAllBytes(input, assembly);
            var services = new ServiceCollection().AddNetWasmCompiler();
            if (files is not null)
            {
                services.Replace(ServiceDescriptor.Singleton<IUnitFileWriter>(files));
                services.Replace(ServiceDescriptor.Singleton<IUnitFileDeleter>(files));
                services.Replace(ServiceDescriptor.Singleton<IUnitFileRestamper>(files));
            }
            using var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(new CompilerOptions(input, [_assets.CoreLib],
                "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0)
            {
                HotReloadAssemblies = hotReload ? ["Source"] : [],
                IntermediateOutputPath = Output,
                CompiledUnits = true,
            }).ApplicationModule;
        }

        public void Dispose() => _assets.Dispose();
    }

    // Writes and deletes as a compile does, and says so before each.
    private sealed class WatchedFiles(Action<string> before) : IUnitFileWriter, IUnitFileDeleter, IUnitFileRestamper
    {
        private readonly UnitFileWriter _writer = new();
        private readonly UnitFileDeleter _deleter = new();
        private readonly UnitFileRestamper _stamps = new();

        public void Write(string path, Action<Stream> write)
        {
            before("write " + Path.GetFileName(path));
            _writer.Write(path, write);
        }

        public void Delete(string path)
        {
            before("delete " + Path.GetFileName(path));
            _deleter.Delete(path);
        }

        public bool Restamp(string path, Guid from, Guid to)
        {
            before("stamp " + Path.GetFileName(path));
            return _stamps.Restamp(path, from, to);
        }
    }

    private sealed class Bytes : IEqualityComparer<byte[]>
    {
        public static readonly Bytes Instance = new();

        public bool Equals(byte[]? left, byte[]? right) => left.AsSpan().SequenceEqual(right);

        public int GetHashCode(byte[] bytes) => bytes.Length;
    }
}
