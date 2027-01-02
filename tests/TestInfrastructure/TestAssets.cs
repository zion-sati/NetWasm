// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NetWasm.TestInfrastructure;

public sealed class TestAssets : IDisposable
{
    public const string RepositoryRootEnvironmentVariable =
        "NETWASM_TEST_REPOSITORY_ROOT";

    private TestAssets(
        string directory,
        string root,
        string coreLib,
        string library,
        string application)
    {
        Directory = directory;
        Root = root;
        CoreLib = coreLib;
        Library = library;
        Application = application;
    }

    // The CoreLib variants these assets compiled.
    private readonly ConcurrentDictionary<string, byte> _variants = new(StringComparer.Ordinal);

    public string Directory { get; }
    public string Root { get; }
    public string CoreLib { get; }

    // CoreLib and NetWasm.App's assemblies: what a fixture compiled through the Roslyn API references.
    public IReadOnlyList<string> Framework => [CoreLib, .. FrameworkReferences(Root)];
    public string Library { get; }
    public string Application { get; }

    public static TestAssets Create()
    {
        var root = FindRepositoryRoot();
        var directory = Path.Combine(
            Path.GetTempPath(),
            "netwasm-tests-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        var coreLib = Path.Combine(
            root,
            "src",
            "NetWasm.CoreLib",
            "bin",
            "Release",
            "net10.0",
            "NetWasm.CoreLib.dll");
        var library = Path.Combine(directory, "Fixture.Library.dll");
        var application = Path.Combine(directory, "Fixture.Application.dll");
        Compile(
            root,
            coreLib,
            library,
            Path.Combine(
                root,
                "tests",
                "end-to-end",
                "compiler-pipeline",
                "fixtures",
                "Library.cs"));
        Compile(
            root,
            coreLib,
            application,
            Path.Combine(
                root,
                "tests",
                "end-to-end",
                "compiler-pipeline",
                "fixtures",
                "Application.cs"),
            library);
        return new TestAssets(directory, root, coreLib, library, application);
    }

    public string CompileSource(string assemblyName, string source, params string[] references)
        => CompileSourceCore(assemblyName, source, allowUnsafe: false, references);

    // Embeds the given files as manifest resources under the given names, as an ILLink.Substitutions.xml is.
    public string CompileSourceWithResources(
        string assemblyName, string source, IReadOnlyList<(string Path, string Name)> resources, bool optimize = false)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(Root, CoreLib, output, [sourcePath], allowUnsafe: false, optimize, [], resources: resources);
        return output;
    }

    // Runs the given analyzers, such as source generators, as a consumer build does.
    public string CompileSourceWithAnalyzers(
        string assemblyName, string source, IReadOnlyList<string> analyzers, bool optimize = false)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(Root, CoreLib, output, [sourcePath], allowUnsafe: false, optimize, [], analyzers: analyzers);
        return output;
    }

    public string CompileSourceWithPortablePdb(
        string assemblyName,
        string source,
        bool optimize = false,
        params string[] references)
        => CompileSourceWithPortablePdb(
            assemblyName,
            source,
            optimize,
            sourceLinkJson: null,
            references);

    // A #line path without a drive gets the source's drive on Windows. This names it in the symbols as it was written.
    public string CompileSourceWithPortablePdbUnder(string root, string assemblyName, string source) =>
        CompileSourceWithPortablePdb(assemblyName, source, optimize: false, sourceLinkJson: null, [],
            pathMap: Path.GetFullPath(root, Directory) + "=" + root);

    // Compiles the files under their own names, as a project's.
    public string CompileFilesWithPortablePdb(string assemblyName, bool optimize, params (string Name, string Source)[] files)
    {
        var output = Path.Combine(Directory, assemblyName + ".dll");
        string[] paths = [.. files.Select(file => Path.Combine(Directory, file.Name))];
        foreach (var (path, file) in paths.Zip(files)) File.WriteAllText(path, file.Source);
        Compile(Root, CoreLib, output, paths, allowUnsafe: false, optimize, [], emitPortablePdb: true);
        return output;
    }

    public string CompileSourceWithPortablePdbAndSourceLink(
        string assemblyName,
        string source,
        string sourceLinkJson,
        bool optimize = false,
        params string[] references) => CompileSourceWithPortablePdb(
            assemblyName,
            source,
            optimize,
            sourceLinkJson,
            references);

    private string CompileSourceWithPortablePdb(
        string assemblyName,
        string source,
        bool optimize,
        string? sourceLinkJson,
        string[] references,
        string? pathMap = null)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        var sourceLinkPath = sourceLinkJson is null
            ? null
            : Path.Combine(Directory, assemblyName + ".sourcelink.json");
        File.WriteAllText(sourcePath, source);
        if (sourceLinkPath is not null)
        {
            File.WriteAllText(sourceLinkPath, sourceLinkJson);
        }
        Compile(
            Root,
            CoreLib,
            output,
            [sourcePath],
            allowUnsafe: false,
            optimize,
            references,
            emitPortablePdb: true,
            sourceLinkPath: sourceLinkPath,
            pathMap: pathMap);
        return output;
    }

    public string CompileSourceWithCompiler(
        string assemblyName,
        string source,
        string sdkVersion,
        string languageVersion,
        IReadOnlyList<string>? features = null,
        bool allowUnsafe = false,
        bool warningsAsErrors = false,
        params string[] references)
        => CompileSourceWithCompiler(
            assemblyName, source, sdkVersion, languageVersion, optimize: false,
            features, allowUnsafe, warningsAsErrors, references);

    public string CompileSourceWithCompiler(
        string assemblyName,
        string source,
        string sdkVersion,
        string languageVersion,
        bool optimize,
        IReadOnlyList<string>? features = null,
        bool allowUnsafe = false,
        bool warningsAsErrors = false,
        params string[] references)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(
            Root,
            CoreLib,
            output,
            [sourcePath],
            allowUnsafe,
            optimize,
            references,
            sdkVersion,
            languageVersion,
            features,
            warningsAsErrors);
        return output;
    }

    // The SDK compiler's assembly with its portable PDB, for a test that reads the sequence points.
    public string CompileSourceWithCompilerAndPdb(
        string assemblyName,
        string source,
        IReadOnlyList<string>? features = null,
        bool allowUnsafe = false)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(Root, CoreLib, output, [sourcePath], allowUnsafe, optimize: false, [], RepositorySdkVersion, "latest",
            features, emitPortablePdb: true);
        return output;
    }

    public string CompileSourceWithDesktopFramework(
        string assemblyName,
        string source,
        string sdkVersion,
        string frameworkVersion,
        string languageVersion,
        IReadOnlyList<string>? features = null,
        bool allowUnsafe = false,
        bool warningsAsErrors = false)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        var dotnetRoot = Path.GetDirectoryName(DotNetHost.Executable)
            ?? throw new InvalidOperationException("dotnet root is unavailable");
        var referenceDirectory = Path.Combine(
            dotnetRoot,
            "packs",
            "Microsoft.NETCore.App.Ref",
            frameworkVersion,
            "ref",
            "net11.0");
        if (!System.IO.Directory.Exists(referenceDirectory))
        {
            throw new InvalidOperationException(
                $"Pinned desktop reference pack is unavailable: {referenceDirectory}");
        }
        var references = System.IO.Directory
            .EnumerateFiles(referenceDirectory, "*.dll", SearchOption.TopDirectoryOnly)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Compile(
            Root,
            null,
            output,
            [sourcePath],
            allowUnsafe,
            optimize: false,
            references,
            sdkVersion,
            languageVersion,
            features,
            warningsAsErrors);
        return output;
    }

    public string CompileOptimizedSource(
        string assemblyName,
        string source,
        params string[] references)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(
            Root,
            CoreLib,
            output,
            [sourcePath],
            allowUnsafe: false,
            optimize: true,
            references: references);
        return output;
    }

    public string CompileSourceFiles(
        string assemblyName,
        IReadOnlyList<string> sources,
        params string[] references) =>
        CompileSourceFilesCore(assemblyName, sources, optimize: false, references: references);

    public string CompileOptimizedSourceFiles(
        string assemblyName,
        IReadOnlyList<string> sources,
        params string[] references) =>
        CompileSourceFilesCore(assemblyName, sources, optimize: true, references: references);

    public string CompileUnsafeSource(
        string assemblyName,
        string source,
        params string[] references) =>
        CompileSourceCore(assemblyName, source, allowUnsafe: true, references);

    public string CompileOptimizedUnsafeSource(
        string assemblyName,
        string source,
        params string[] references)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(
            Root,
            CoreLib,
            output,
            [sourcePath],
            allowUnsafe: true,
            optimize: true,
            references: references);
        return output;
    }

    // A variant stands in for CoreLib, so it keeps CoreLib's assembly name, by which the compiler knows CoreLib's own
    // types from a program's namesakes; each variant gets a directory of its own.
    public string CompileCoreLibVariant(string variant, string additionalSource)
    {
        var sourcePath = Path.Combine(Directory, variant + ".Additional.cs");
        var variantDirectory = System.IO.Directory.CreateDirectory(Path.Combine(Directory, variant)).FullName;
        var output = Path.Combine(variantDirectory, "NetWasm.CoreLib.dll");
        _variants.TryAdd(output, 0);
        var coreLibDirectory = Path.Combine(Root, "src", "NetWasm.CoreLib");
        File.WriteAllText(sourcePath, additionalSource);
        var sources = System.IO.Directory
            .EnumerateFiles(coreLibDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains(
                Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                StringComparison.Ordinal))
            .Append(sourcePath)
            .Order(StringComparer.Ordinal)
            .ToArray();
        // As the CoreLib project, so the upstream intrinsics sources keep
        // their public surface, with the symbols the SDK and the project define
        // for it, which upstream sources test (#if NET) and the ports' marked
        // NetWasm deviations select (#if NETWASM), its preview language version
        // (upstream files port verbatim, Padding.cs's safe modifier among them)
        // and its LibraryImport generator, which implements the C library's
        // math functions.
        Compile(
            Root,
            null,
            output,
            sources,
            allowUnsafe: true,
            optimize: false,
            references: [],
            languageVersion: "preview",
            defines: ["SYSTEM_PRIVATE_CORELIB", "NETWASM", "NET", "NETCOREAPP"],
            analyzers: LibraryImportGenerator(Root));
        return output;
    }

    // The CoreLib project's analyzers: the LibraryImport generator from the reference pack of the pinned SDK's own
    // runtime, the version the SDK's BundledVersions.props names, as MSBuild resolves it.
    private static string[] LibraryImportGenerator(string root)
    {
        var dotnetRoot = Path.GetDirectoryName(DotNetHost.Executable)
            ?? throw new InvalidOperationException("dotnet root is unavailable");
        var bundledVersions = Path.Combine(
            dotnetRoot, "sdk", ReadSdkVersion(root), "Microsoft.NETCoreSdk.BundledVersions.props");
        var runtimeVersion = File.ReadAllText(bundledVersions)
            .Split("<BundledNETCoreAppPackageVersion>", StringSplitOptions.None)[1]
            .Split('<')[0];
        var directory = Path.Combine(
            dotnetRoot, "packs", "Microsoft.NETCore.App.Ref", runtimeVersion, "analyzers", "dotnet", "cs");
        string[] analyzers =
        [
            Path.Combine(directory, "Microsoft.Interop.LibraryImportGenerator.dll"),
            Path.Combine(directory, "Microsoft.Interop.SourceGeneration.dll"),
        ];
        foreach (var analyzer in analyzers)
        {
            if (!File.Exists(analyzer))
            {
                throw new InvalidOperationException($"The SDK's LibraryImport generator is unavailable: {analyzer}");
            }
        }
        return analyzers;
    }

    public string CompileSourceAgainstCoreLib(
        string assemblyName,
        string source,
        string coreLib)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(Root, coreLib, output, [sourcePath], allowUnsafe: false, optimize: false, references: [],
            frameworkReferences: !_variants.ContainsKey(coreLib));
        return output;
    }

    // Compiles source that declares its own System types, or references the assembly that does (-nostdlib).
    public string CompileSourceWithoutCoreLib(string assemblyName, string source, params string[] references)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(Root, null, output, [sourcePath], allowUnsafe: true, optimize: true, references: references);
        return output;
    }

    // The System library the SDK ships for barebones programs.
    public string CompileBarebonesLibrary()
    {
        var project = Path.Combine(Root, "src", "NetWasm.Barebones");
        var output = Path.Combine(Directory, "NetWasm.CoreLib.dll");
        var settings = XDocument.Load(Path.Combine(project, "NetWasm.Barebones.csproj"));
        var defines = settings.Descendants("DefineConstants").Single().Value.Split(';').Where(static name => name[0] != '$').ToArray();
        var shared = settings.Descendants("Compile")
            .Select(file => Path.GetFullPath(Path.Combine(project, file.Attribute("Include")!.Value)));
        var sources = System.IO.Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories)
            .Where(file => Path.GetRelativePath(project, file).Split(Path.DirectorySeparatorChar)[0] is not ("bin" or "obj"))
            .Concat(shared)
            .Order(StringComparer.Ordinal);
        var languageVersion = settings.Descendants("LangVersion").Single().Value;
        Compile(Root, null, output, [.. sources], allowUnsafe: true, optimize: true, references: [], languageVersion: languageVersion, defines: defines);
        return output;
    }

    private string CompileSourceCore(
        string assemblyName,
        string source,
        bool allowUnsafe,
        params string[] references)
    {
        var sourcePath = Path.Combine(Directory, assemblyName + ".cs");
        var output = Path.Combine(Directory, assemblyName + ".dll");
        File.WriteAllText(sourcePath, source);
        Compile(Root, CoreLib, output, sourcePath, allowUnsafe, references);
        return output;
    }

    private string CompileSourceFilesCore(
        string assemblyName,
        IReadOnlyList<string> sources,
        bool optimize,
        params string[] references)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
        {
            throw new ArgumentException("At least one source file is required.", nameof(sources));
        }

        var sourcePaths = sources
            .Select((source, index) =>
            {
                var path = Path.Combine(Directory, $"{assemblyName}.{index}.cs");
                File.WriteAllText(path, source);
                return path;
            })
            .ToArray();
        var output = Path.Combine(Directory, assemblyName + ".dll");
        Compile(
            Root,
            CoreLib,
            output,
            sourcePaths,
            allowUnsafe: false,
            optimize: optimize,
            references: references);
        return output;
    }

    public void Dispose()
    {


        System.IO.Directory.Delete(Directory, recursive: true);
    }

    private static void Compile(
        string root,
        string? coreLib,
        string output,
        string source,
        params string[] references)
        => Compile(root, coreLib, output, source, allowUnsafe: false, references);

    private static void Compile(
        string root,
        string? coreLib,
        string output,
        string source,
        bool allowUnsafe,
        params string[] references)
        => Compile(root, coreLib, output, [source], allowUnsafe, references);

    private static void Compile(
        string root,
        string? coreLib,
        string output,
        string[] sources,
        bool allowUnsafe,
        params string[] references)
        => Compile(root, coreLib, output, sources, allowUnsafe, optimize: false, references);

    private static void Compile(
        string root,
        string? coreLib,
        string output,
        string[] sources,
        bool allowUnsafe,
        bool optimize,
        string[] references,
        string? sdkVersionOverride = null,
        string languageVersion = "latest",
        IReadOnlyList<string>? features = null,
        bool warningsAsErrors = false,
        bool emitPortablePdb = false,
        string? sourceLinkPath = null,
        IReadOnlyList<string>? defines = null,
        IReadOnlyList<string>? analyzers = null,
        IReadOnlyList<(string Path, string Name)>? resources = null,
        bool frameworkReferences = true,
        string? pathMap = null)
    {
        var sdkVersion = sdkVersionOverride ?? ReadSdkVersion(root);
        var dotnet = DotNetHost.Executable;
        var csc = Path.Combine(
            Path.GetDirectoryName(dotnet)!,
            "sdk",
            sdkVersion,
            "Roslyn",
            "bincore",
            "csc.dll");
        var start = new ProcessStartInfo(dotnet)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.ArgumentList.Add(csc);
        string[] arguments =
        [
            "-nologo",
            "-noconfig",
            "-nostdlib",
            "-langversion:" + languageVersion,
            "-define:" + string.Join(';', ["NETWASM_REF_STRUCT_GENERICS", "NETWASM_REGEX_STRING_CREATE", "SYSTEM_TEXT_REGULAREXPRESSIONS", .. defines ?? []]),
            "-deterministic+",
            optimize ? "-optimize+" : "-optimize-",
            "-target:library",
            "-runtimemetadataversion:v4.0.30319",
            "-out:" + output,
        ];
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        foreach (var (path, name) in resources ?? [])
        {
            start.ArgumentList.Add($"-resource:{path},{name}");
        }
        if (emitPortablePdb)
        {
            start.ArgumentList.Add("-debug:portable");
            start.ArgumentList.Add("-pdb:" + Path.ChangeExtension(output, ".pdb"));
        }
        if (pathMap is not null)
        {
            start.ArgumentList.Add("-pathmap:" + pathMap);
        }
        if (sourceLinkPath is not null)
        {
            start.ArgumentList.Add("-sourcelink:" + sourceLinkPath);
        }
        if (features is { Count: > 0 })
        {
            start.ArgumentList.Add("-features:" + string.Join(",", features));
        }
        if (coreLib is not null)
        {
            start.ArgumentList.Add("-reference:" + coreLib);
        }
        // NetWasm.App's assemblies with NetWasm's CoreLib; a library built for netstandard has netstandard.dll alone, and
        // a fixture of a CoreLib variant the variant alone (NetWasm.App's assemblies are built against CoreLib itself).
        if (frameworkReferences && coreLib is not null && Path.GetFileName(coreLib) == "NetWasm.CoreLib.dll")
        {
            var explicitNames = references.Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.Ordinal);
            foreach (var framework in FrameworkReferences(root).Where(path => !explicitNames.Contains(Path.GetFileNameWithoutExtension(path))))
            {
                start.ArgumentList.Add("-reference:" + framework);
            }
        }
        if (allowUnsafe)
        {
            start.ArgumentList.Add("-unsafe+");
        }
        if (warningsAsErrors)
        {
            start.ArgumentList.Add("-warnaserror+");
        }
        foreach (var reference in references)
        {
            start.ArgumentList.Add("-reference:" + reference);
        }
        foreach (var analyzer in analyzers ?? [])
        {
            start.ArgumentList.Add("-analyzer:" + analyzer);
        }
        foreach (var source in sources)
        {
            start.ArgumentList.Add(source);
        }
        using var process = Process.Start(start)
                            ?? throw new InvalidOperationException("failed to start Roslyn");
        var standardOutput = process.StandardOutput.ReadToEnd();
        var standardError = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new RoslynCompilationException(
                $"exit code {process.ExitCode}{Environment.NewLine}{standardOutput}{standardError}");
        }
    }

    // NetWasm.App.Ref's netstandard.dll, which its build generates: each .NET Standard 2.1 type forwarded to
    // CoreLib or the library that owns it.
    public static string StandardFacade(string root) =>
        Path.Combine(root, "src", "NetWasm.App.Ref", "bin", "Release", "net10.0", "standard-facade", "netstandard.dll");

    // NetWasm.App's assemblies, as src/NetWasm.App.Runtime collects them.
    public static IReadOnlyList<string> FrameworkAssemblies(string root) =>
        AssembliesIn(Path.Combine(root, "src", "NetWasm.App.Runtime", "bin", "Release", "net10.0", "framework"));

    // NetWasm.App.Ref's framework facades, which its build generates: .NET's names for the assemblies NetWasm.App does not
    // ship, each forwarding to CoreLib or the library that owns the type.
    public static IReadOnlyList<string> FrameworkFacades(string root) =>
        AssembliesIn(Path.Combine(root, "src", "NetWasm.App.Ref", "bin", "Release", "net10.0", "framework-facades"));

    // What an application compiles against.
    public static IReadOnlyList<string> FrameworkReferences(string root) => [.. FrameworkAssemblies(root), .. FrameworkFacades(root)];

    private static IReadOnlyList<string> AssembliesIn(string directory) =>
        System.IO.Directory.Exists(directory)
            ? [.. System.IO.Directory.GetFiles(directory, "*.dll").Order(StringComparer.Ordinal)]
            : [];

    // The references a compile needs: the given ones, plus each NetWasm.App assembly they reach, as the SDK
    // passes the framework's assemblies with an application's own.
    public static IReadOnlyList<string> WithFrameworkReferences(string entryAssembly, IEnumerable<string> references)
    {
        var result = references.ToList();
        var framework = FrameworkReferences(FindRepositoryRoot())
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path)!, StringComparer.Ordinal);
        var present = result.Select(path => Path.GetFileNameWithoutExtension(path)!).ToHashSet(StringComparer.Ordinal);
        var pending = new Queue<string>([entryAssembly, .. result]);
        while (pending.TryDequeue(out var path))
        {
            if (!File.Exists(path))
            {
                continue;
            }
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            // A file that is not an assembly reaches nothing; compiling it reports it.
            bool hasMetadata;
            try
            {
                hasMetadata = pe.HasMetadata;
            }
            catch (BadImageFormatException)
            {
                continue;
            }
            if (!hasMetadata)
            {
                continue;
            }
            var metadata = pe.GetMetadataReader();
            foreach (var handle in metadata.AssemblyReferences)
            {
                var name = metadata.GetString(metadata.GetAssemblyReference(handle).Name);
                if (framework.TryGetValue(name, out var frameworkPath) && present.Add(name))
                {
                    result.Add(frameworkPath);
                    pending.Enqueue(frameworkPath);
                }
            }
        }
        return result;
    }

    // The SDK version global.json pins for the repository build.
    public static string RepositorySdkVersion => s_repositorySdkVersion.Value;

    private static readonly Lazy<string> s_repositorySdkVersion =
        new(static () => ReadSdkVersion(FindRepositoryRoot()));

    private static string ReadSdkVersion(string root) =>
        File.ReadAllText(Path.Combine(root, "global.json"))
            .Split("\"version\": \"", StringSplitOptions.None)[1]
            .Split('"')[0];

    public static string FindRepositoryRoot()
    {
        return ResolveRepositoryRoot(
            AppContext.BaseDirectory,
            Environment.GetEnvironmentVariable(RepositoryRootEnvironmentVariable));
    }

    internal static string FindRepositoryRoot(string? startDirectory)
    {
        return ResolveRepositoryRoot(
            startDirectory ?? AppContext.BaseDirectory,
            Environment.GetEnvironmentVariable(RepositoryRootEnvironmentVariable));
    }

    internal static string ResolveRepositoryRoot(
        string startDirectory,
        string? configuredRoot)
    {
        if (configuredRoot is not null)
        {
            var fullPath = Path.GetFullPath(configuredRoot);
            if (!File.Exists(Path.Combine(fullPath, "global.json")) ||
                !File.Exists(Path.Combine(fullPath, "NetWasm.slnx")))
            {
                throw new InvalidOperationException(
                    $"{RepositoryRootEnvironmentVariable} does not identify the NetWasm repository root.");
            }

            return fullPath;
        }

        var current = new DirectoryInfo(startDirectory);
        while (current is not null &&
               !File.Exists(Path.Combine(current.FullName, "global.json")))
        {
            current = current.Parent;
        }
        return current?.FullName
            ?? throw new InvalidOperationException("repository root was not found");
    }
}

public sealed partial class RoslynCompilationException : InvalidOperationException
{
    public RoslynCompilationException(string compilerOutput)
        : base("Roslyn rejected the fixture:" + Environment.NewLine + compilerOutput)
    {
        DiagnosticCodes = DiagnosticCodePattern()
            .Matches(compilerOutput)
            .Select(match => match.Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    public IReadOnlyList<string> DiagnosticCodes { get; }

    // Roslyn's own codes and those of NetWasm's source generator.
    [GeneratedRegex(@"\b(?:CS\d{4}|NWJS\d{3})\b", RegexOptions.CultureInvariant)]
    private static partial Regex DiagnosticCodePattern();
}
