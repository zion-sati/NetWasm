// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class HeldAssemblyLoaderTests : IDisposable
{
    private const string Source = """
        using System.Runtime.InteropServices;
        namespace Held;
        public static class Texts
        {
            [DllImport("mule", EntryPoint = "config")] public static extern int None(int op);
            [DllImport("mule", EntryPoint = "config")] public static extern int Value(int op, int value);
            public static int Length(string text) => text.Length;
        }
        """;

    private static readonly ImmutableDictionary<string, string> NoAliases = ImmutableDictionary<string, string>.Empty;

    private readonly TestAssets _assets = TestAssets.Create();
    private readonly HeldAssemblies _held = new();
    private readonly Counting _files = new(new ManagedAssemblyLoader(
        new ManagedAssemblyImageReader(),
        new ValueTypeDefinitionStackKindResolver(),
        new NativeImportDeclarationReader(new NativeParameterFactsReader(), new NativeImportAttributeReader()),
        new NativeCallbackDeclarationReader()));
    private readonly Numbers _numbers = new();
    private readonly Planner _planner = new();
    private readonly NotingVariadicCallPlannerFactory _planners = new();

    public void Dispose() => _assets.Dispose();

    [Fact]
    public void AnUnchangedAssemblyIsParsedOnce()
    {
        var path = _assets.CompileSource("Held", Source);

        using var first = Load(path);
        first.Dispose();
        using var second = Load(path);

        Assert.Equal(1, _files.Loads);
        Assert.NotSame(first, second);
        Assert.Same(first.Metadata, second.Metadata);
        // The end of a compile leaves it as it is for the next one.
        var length = second.Methods.Values.Single(static method => method.Name == "Length");
        Assert.NotEmpty(second.PortableExecutableReader.GetMethodBody(length.RelativeVirtualAddress).GetILBytes()!);
        Assert.Throws<ObjectDisposedException>(() => first.PortableExecutableReader);
    }

    [Fact]
    public void AnEditedAssemblyIsParsedAgainAndTheOldOneLetGo()
    {
        var path = _assets.CompileSource("Held", Source);
        using var first = Load(path);
        _assets.CompileSource("Held", Source.Replace("text.Length", "text.Length + 1", StringComparison.Ordinal));
        // Both would take twice the memory.
        _files.Loading = () => Assert.Empty(_held.ByPath);

        using var second = Load(path);

        Assert.Equal(2, _files.Loads);
        Assert.Same(second.Metadata, Assert.Single(_held.ByPath).Value.Assembly.Metadata);
        Assert.Equal(File.ReadAllBytes(path), second.Image.ToArray());
    }

    // Such as the assembly of the edit before, or a package's in the folder of another version.
    [Fact]
    public void ACompileHasTheAssembliesThatItAskedForAndLeavesThoseBeforeAsTheyAre()
    {
        var (shared, first, second) = (Copy("shared"), Copy("first"), Copy("second"));
        foreach (var path in new[] { shared, first }) Load(path).Dispose();
        var before = _held.ByPath.ToArray();
        var next = new HeldAssemblies();
        var loader = Loader(next);

        // A compile can ask twice.
        foreach (var path in new[] { shared, second, second }) loader.Load(path, NoAliases, nativeVariadics: _planner, definitions: _numbers).Dispose();

        Assert.Equal(3, _files.Loads);
        Assert.Equal(new[] { shared, second }.Order(), next.ByPath.Keys.Order());
        Assert.Same(_held.ByPath[shared], next.ByPath[shared]);
        Assert.Equal(before, _held.ByPath);

        string Copy(string folder)
        {
            var path = Path.Combine(Directory.CreateDirectory(Path.Combine(_assets.Directory, folder)).FullName, "Held.dll");
            File.Copy(_assets.CompileSource("Held", Source), path);
            return path;
        }
    }

    [Fact]
    public void AnAssemblyWhoseSurroundingsChangedIsParsedAgain()
    {
        var path = _assets.CompileSource("Held", Source);
        Load(path).Dispose();

        // Other numbers of its definitions.
        _numbers.AreOfTheImage = false;
        Load(path).Dispose();
        Load(path).Dispose();
        Assert.Equal(2, _files.Loads);

        // Another assembly that a name in it leads to.
        var aliases = NoAliases.Add("one", "other");
        Load(path, aliases).Dispose();
        Load(path, NoAliases.Add("one", "other")).Dispose();
        Assert.Equal(3, _files.Loads);
        Load(path, NoAliases.Add("one", "another")).Dispose();
        Assert.Equal(4, _files.Loads);
        Load(path, NoAliases.Add("two", "another")).Dispose();
        Assert.Equal(5, _files.Loads);

        // The native library has another function of that name.
        _planner.Count = 1;
        using var variadic = Load(path, NoAliases.Add("two", "another"));
        Assert.Equal(6, _files.Loads);
        // What was asked of the one before is not among them.
        Assert.Equal(1, Assert.Single(_held.ByPath[path].VariadicCalls).FixedParameters);
        Assert.NotNull(variadic.Methods.Values.Single(static method => method.Name == "Value" && method.NativeMarshallingStub is not null).NativeMarshallingStub!.Variadic);
        Load(path, NoAliases.Add("two", "another")).Dispose();
        Assert.Equal(6, _files.Loads);

        var forwarders = ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>.Empty;
        Load(path, NoAliases.Add("two", "another"), forwarders).Dispose();
        Assert.Equal(7, _files.Loads);
    }

    // Its stubs are laid with that struct, which may be another one after the next edit.
    [Theory]
    [InlineData("""public static class Native { [DllImport("mule")] public static extern int Take(Other.Pair pair); }""")]
    [InlineData("""public static unsafe class Native { public static int Take(delegate* unmanaged<Other.Pair, int> take, Other.Pair pair) => take(pair); }""")]
    [InlineData("""[UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int Take(Other.Pair pair);""")]
    public void AnAssemblyThatPassesAStructOfAnotherOneIsNotHeld(string native)
    {
        var other = _assets.CompileSource("Other", "namespace Other; public struct Pair { public int One; public string Two; }");
        var path = _assets.CompileUnsafeSource("Held", "using System.Runtime.InteropServices;\n" + native, other);

        using var first = Load(path);
        using var second = Load(path);

        Assert.True(first.HasStructsOfOthers);
        Assert.Equal(2, _files.Loads);
        Assert.Empty(_held.ByPath);
    }

    [Fact]
    public void ABuildWithoutNativeLibrariesHoldsItToo()
    {
        var path = _assets.CompileSource("Held", Source);

        Loader().Load(path, NoAliases, definitions: _numbers).Dispose();
        using var second = Loader().Load(path, NoAliases, definitions: _numbers);

        Assert.Equal(1, _files.Loads);
        Assert.Null(Assert.Single(_held.ByPath[path].VariadicCalls).FixedParameters);
    }

    // A full compile, and the assemblies that are read for their names alone.
    [Fact]
    public void WithoutNumbersNothingIsHeld()
    {
        var path = _assets.CompileSource("Held", Source);

        using var first = Loader().Load(path, NoAliases);
        using var second = Loader().Load(path, NoAliases);

        Assert.Equal(2, _files.Loads);
        Assert.Empty(_held.ByPath);
    }

    [Fact]
    public void EqualForwardersAreTheSame()
    {
        ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity> Forward(string name, string to) =>
            ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>.Empty.Add((new("Facade"), name), new(to));
        var files = new Forwarders { Read = Forward("A", "One") };
        var reader = new HeldTypeForwarderReader(files, _held, _held);
        var first = reader.Read([]);

        files.Read = Forward("A", "One");
        Assert.Same(first, reader.Read([]));
        foreach (var other in new[] { Forward("A", "Two"), Forward("B", "Two"), Forward("B", "Two").Add((new("Facade"), "C"), new("Two")), Forward("B", "Two") })
        {
            files.Read = other;
            Assert.Same(other, reader.Read([]));
        }

        // Another compile has them too, and leaves those before as they are.
        var next = new HeldAssemblies();
        var last = _held.TypeForwarders;
        files.Read = Forward("B", "Two");
        Assert.Same(last, new HeldTypeForwarderReader(files, _held, next).Read([]));
        Assert.Same(last, next.TypeForwarders);
        files.Read = Forward("B", "One");
        Assert.Same(files.Read, new HeldTypeForwarderReader(files, _held, next).Read([]));
        Assert.Same(files.Read, next.TypeForwarders);
        Assert.Same(last, _held.TypeForwarders);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        var images = new ManagedAssemblyImageReader();
        Assert.Throws<ArgumentNullException>("files", () => new HeldAssemblyLoader(null!, images, _planners, _held, _held));
        Assert.Throws<ArgumentNullException>("images", () => new HeldAssemblyLoader(_files, null!, _planners, _held, _held));
        Assert.Throws<ArgumentNullException>("planners", () => new HeldAssemblyLoader(_files, images, null!, _held, _held));
        Assert.Throws<ArgumentNullException>("last", () => new HeldAssemblyLoader(_files, images, _planners, null!, _held));
        Assert.Throws<ArgumentNullException>("next", () => new HeldAssemblyLoader(_files, images, _planners, _held, null!));
        Assert.Throws<ArgumentNullException>("files", () => new HeldTypeForwarderReader(null!, _held, _held));
        Assert.Throws<ArgumentNullException>("last", () => new HeldTypeForwarderReader(new Forwarders(), null!, _held));
        Assert.Throws<ArgumentNullException>("next", () => new HeldTypeForwarderReader(new Forwarders(), _held, null!));
        Assert.Throws<ArgumentNullException>("planner", () => _planners.Create(null!));
    }

    private HeldAssemblyLoader Loader(HeldAssemblies? next = null) => new(_files, new ManagedAssemblyImageReader(), _planners, _held, next ?? _held);

    private ManagedAssembly Load(string path, ImmutableDictionary<string, string>? aliases = null,
        ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>? forwarders = null) =>
        Loader().Load(path, aliases ?? NoAliases, forwarders, nativeVariadics: _planner, definitions: _numbers);

    private sealed class Counting(IManagedAssemblyLoader files) : IManagedAssemblyLoader
    {
        public int Loads { get; private set; }

        public Action? Loading { get; set; }

        public ManagedAssembly Load(string path, ImmutableDictionary<string, string> referenceAssemblyAliases,
            ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>? typeForwarders = null, INativeImportBinder? nativeBinding = null,
            INativeVariadicCallPlanner? nativeVariadics = null, JavaScriptImportBinding? javaScriptBinding = null, IDefinitionAssigner? definitions = null)
        {
            Loads++;
            Loading?.Invoke();
            return files.Load(path, referenceAssemblyAliases, typeForwarders, nativeBinding, nativeVariadics, javaScriptBinding, definitions);
        }
    }

    // The image's own numbers, or each table's in the other order.
    private sealed class Numbers : IDefinitionAssigner
    {
        public bool AreOfTheImage { get; set; } = true;

        public AssignedDefinitions Assign(AssemblyIdentity assembly, PEReader image, MetadataReader reader)
        {
            if (AreOfTheImage) return AssignedDefinitions.Image;
            var tokens = new Dictionary<int, int>();
            foreach (var table in new[] { TableIndex.TypeDef, TableIndex.Field, TableIndex.MethodDef, TableIndex.Property, TableIndex.Event })
            {
                var rows = reader.GetTableRowCount(table);
                for (var row = 1; row <= rows; row++) tokens.Add(((int)table << 24) + row, ((int)table << 24) + (table == TableIndex.TypeDef ? row : rows + 1 - row));
            }
            return new(new(tokens), DefinitionNames.Image);
        }
    }

    private sealed class Planner : INativeVariadicCallPlanner
    {
        public int? Count { get; set; }

        public int? FixedParameters(string libraryName, string entryPoint, IReadOnlyCollection<MethodSignatureModel> declarations) => Count;
    }

    private sealed class Forwarders : ITypeForwarderReader
    {
        public ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity> Read { get; set; } =
            ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>.Empty;

        ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity> ITypeForwarderReader.Read(IEnumerable<string> paths,
            ImmutableDictionary<string, string>? referenceAssemblyAliases, IEnumerable<string>? metadataReferencePaths) => Read;
    }
}
