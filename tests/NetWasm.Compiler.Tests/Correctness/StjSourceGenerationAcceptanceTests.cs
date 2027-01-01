// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Security.Cryptography;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class StjSourceGenerationAcceptanceTests
{
    [Fact]
    public void GeneratedNullableMetadataResolvesAliasedGenericCallsExactly()
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        using var built = SourceGenerationFixtureBuild.Create(
            environment,
            processes,
            CilProfile.Debug);
        var fixture = built.Compilation.Fixture;
        var references = fixture.NetWasmReferencePaths.Insert(
            0,
            Path.Combine(
                environment.RepositoryRoot,
                "src/NetWasm.CoreLib/bin/Release/net10.0/NetWasm.CoreLib.dll"));
        using var metadata = MetadataCompilationTestFactory.Load(
            built.Compilation.NetWasm.AssemblyPath,
            references,
            fixture.ReferenceAssemblyAliases);
        var methods = MetadataCompilationTestActors.MethodFinder(metadata.Snapshot);
        var bodies = MetadataCompilationTestActors.MethodBodies(metadata.Snapshot);
        var factory = methods.FindMethod(
            metadata.Snapshot.EntryAssemblyIdentity,
            "NetWasm.Tests.StjSourceGeneration.Fixture.FixtureJsonContext",
            "Create_NullableInt32");
        var calls = bodies.ReadMethodBody(factory).Instructions
            .Where(instruction => instruction.Operation is CilOperation.Call)
            .Select(instruction => instruction.Operand)
            .OfType<CilOperand.MethodInstance>()
            .Select(operand => operand.Value)
            .ToArray();

        var nullableConverter = Assert.Single(calls, method =>
            method.Definition.Name == "GetNullableConverter");
        Assert.Equal("primitive:i4", Assert.Single(
            nullableConverter.MethodArguments).CanonicalName);
        Assert.Contains(
            "JsonSerializerOptions",
            Assert.Single(nullableConverter.Signature.ParameterSignatureTypes)
                .CanonicalName,
            StringComparison.Ordinal);

        var valueInfo = Assert.Single(calls, method =>
            method.Definition.Name == "CreateValueInfo");
        var valueType = Assert.Single(valueInfo.MethodArguments);
        Assert.Contains("System.Nullable`1", valueType.CanonicalName, StringComparison.Ordinal);
        Assert.Contains("primitive:i4", valueType.CanonicalName, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratedConverterListCountAndNullableWriteHaveConcreteDispatchTargets()
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        using var built = SourceGenerationFixtureBuild.Create(
            environment,
            processes,
            CilProfile.Debug);
        var fixture = built.Compilation.Fixture;
        var references = fixture.NetWasmReferencePaths.Insert(
            0,
            Path.Combine(
                environment.RepositoryRoot,
                "src/NetWasm.CoreLib/bin/Release/net10.0/NetWasm.CoreLib.dll"));

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            built.Compilation.NetWasm.AssemblyPath,
            references,
            "NetWasm.Tests.StjSourceGeneration.Fixture.EntryPoint",
            "Run",
            [],
            ReferenceAssemblyAliases: fixture.ReferenceAssemblyAliases,
            // The platform world, as the fixture's execution compiles (System.Text.Json's integer regular expression
            // reads the monotonic clock).
            WitPath: Path.Combine(environment.RepositoryRoot, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));
        var converterListCountSites = result.Program.DispatchCallSites.Values
            .Where(candidate =>
                candidate.Declaration.Definition.Name == "get_Count" &&
                candidate.Declaration.DeclaringType.CanonicalName.Contains(
                    "ICollection`1",
                    StringComparison.Ordinal) &&
                candidate.Declaration.DeclaringType.CanonicalName.Contains(
                    "JsonConverter",
                    StringComparison.Ordinal))
            .ToArray();

        // None is left where the optimizer names the converters' own list, the only one there is, and reads its count in place.
        Assert.All(converterListCountSites, site =>
            Assert.Contains(site.Targets, target =>
                target.ReceiverType.CanonicalName.Contains(
                    "ConverterList",
                    StringComparison.Ordinal)));

        var nullableWriteSites = result.Program.DispatchCallSites.Values
            .Where(candidate =>
                candidate.Declaration.Definition.Name == "Write" &&
                candidate.Caller.Contains("JsonConverter`1", StringComparison.Ordinal) &&
                candidate.Caller.Contains("System.Nullable`1", StringComparison.Ordinal) &&
                candidate.Caller.Contains("primitive:i4", StringComparison.Ordinal))
            .ToArray();
        Assert.NotEmpty(nullableWriteSites);
        Assert.Contains(
            nullableWriteSites.SelectMany(site => site.Targets),
            target => target.ReceiverType.CanonicalName.Contains(
                "NullableConverter`1",
                StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void OrdinarySourceGeneratedMetadataExecutesForEveryProfileAndTarget(
        string profileName,
        WasmTarget target)
    {
        var profile = Enum.Parse<CilProfile>(profileName);
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var desktop = services.GetRequiredService<IDesktopOracleRunner>();
        var netWasm = services.GetRequiredService<INetWasmOracleRunner>();

        using var built = SourceGenerationFixtureBuild.Create(
            environment,
            processes,
            profile);
        var expected = desktop.Run(built.Compilation, TestContext.Current.CancellationToken);
        var execution = netWasm.CompileAndRun(built.Compilation, target, TestContext.Current.CancellationToken);

        Assert.True(execution.Executed);
        Assert.Equal(target, execution.Target);
        Assert.Equal(expected.Keys.Order(), execution.Observations.Keys.Order());
        foreach (var input in expected.Keys)
        {
            var observation = execution.Observations[input];
            Assert.True(
                observation.Kind == OracleObservationKind.Value,
                $"{profile}/{target}/input={input}: " +
                $"kind={observation.Kind}, detail={observation.Detail}, " +
                $"exception={observation.ExceptionType}, trace={observation.Trace}");
            Assert.Equal(expected[input].Value, observation.Value);
            Assert.Null(observation.ExceptionType);
        }
    }

    // Generated polymorphism metadata: discriminated hierarchies, object-typed values and collections of either, as
    // desktop writes and reads them; a runtime type the context does not describe fails as desktop's does.
    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void GeneratedPolymorphismMatchesDesktopForEveryProfileAndTarget(string profileName, WasmTarget target)
    {
        var profile = Enum.Parse<CilProfile>(profileName);
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var desktop = services.GetRequiredService<IDesktopOracleRunner>();
        var netWasm = services.GetRequiredService<INetWasmOracleRunner>();

        using var built = SourceGenerationFixtureBuild.CreatePolymorphism(environment, processes, profile);
        var expected = desktop.Run(built.Compilation, TestContext.Current.CancellationToken);
        var execution = netWasm.CompileAndRun(built.Compilation, target, TestContext.Current.CancellationToken);

        Assert.True(execution.Executed);
        Assert.Equal(expected.Keys.Order(), execution.Observations.Keys.Order());
        foreach (var input in expected.Keys)
        {
            var observation = execution.Observations[input];
            Assert.True(observation.Kind == OracleObservationKind.Value,
                $"{profile}/{target}/input={input}: kind={observation.Kind}, detail={observation.Detail}, " +
                $"exception={observation.ExceptionType}, trace={observation.Trace}");
            Assert.Equal(expected[input].Value, observation.Value);
        }
    }

    // The code that reads or writes a value by its runtime type.
    private static readonly string[] Polymorphism =
    [
        "System.Text.Json.Serialization.Metadata.PolymorphicTypeResolver::.ctor",
        // With its callee TryGetDerivedJsonTypeInfo inlined.
        "System.Text.Json.Serialization.JsonConverter::ResolvePolymorphicConverter",
        "System.Text.Json.WriteStackFrame::InitializePolymorphicReEntry",
        "System.Text.Json.ReadStack::InitializePolymorphicReEntry",
        "System.Text.Json.JsonSerializerOptions+CachingContext::DetermineNearestAncestor",
        "System.Text.Json.Serialization.Metadata.JsonTypeInfo::get_AncestorPolymorphicType",
    ];

    // The polymorphism fixture declares polymorphic types and object-typed values, so it reaches all of that code.
    [Fact]
    public void ProgramsThatDeclarePolymorphismReachItsCode()
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        using var polymorphic = SourceGenerationFixtureBuild.CreatePolymorphism(environment, processes, CilProfile.Release);

        var polymorphicMethods = ReachedMethods(environment, polymorphic);

        var missing = string.Join(", ", Polymorphism.Where(name => !polymorphicMethods.Contains(name)));
        Assert.True(missing.Length == 0, "Not reached: " + missing);
    }

    // Polymorphism is pay-for-use. .NET 11's generator gives every type polymorphism options, empty unless the type
    // declares derived types; a program whose metadata declares no polymorphic type and no object-typed value should
    // reach none of the code that reads or writes a value by its runtime type.
    [Fact(Skip = "Known issue: every program that uses source-generated System.Text.Json reaches its polymorphism " +
                 "support. Leaving it out needs an optimistic whole-program field analysis, which the compiler does " +
                 "not have yet.")]
    public void ProgramsThatDeclareNoPolymorphismReachNoneOfItsCode()
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        using var plain = SourceGenerationFixtureBuild.Create(environment, processes, CilProfile.Release, targetFramework: "net11.0");

        var plainMethods = ReachedMethods(environment, plain);

        Assert.Equal("", string.Join(", ", Polymorphism.Where(plainMethods.Contains)));
    }

    // Each reached method as its declaring type and name, without the assembly.
    private static ImmutableHashSet<string> ReachedMethods(
        CompilerCorrectnessEnvironment environment,
        SourceGenerationFixtureBuild built)
    {
        var fixture = built.Compilation.Fixture;
        var references = fixture.NetWasmReferencePaths.Insert(
            0,
            Path.Combine(environment.RepositoryRoot, "src/NetWasm.CoreLib/bin/Release/net10.0/NetWasm.CoreLib.dll"));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            built.Compilation.NetWasm.AssemblyPath,
            references,
            fixture.EntryType,
            fixture.WasmEntryMethod,
            [],
            ReferenceAssemblyAliases: fixture.ReferenceAssemblyAliases,
            // The platform world, as the fixture's execution compiles (System.Text.Json's integer regular expression
            // reads the monotonic clock).
            WitPath: Path.Combine(environment.RepositoryRoot, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));
        return [.. result.Program.Methods.Values.Select(body =>
            body.Method.CanonicalName.Split("::")[0][(body.Method.CanonicalName.IndexOf(']', StringComparison.Ordinal) + 1)..] +
            "::" + body.Method.Definition.Name)];
    }

    [Fact]
    public void GeneratedMixedShapeDeserializesWithAdditionalGeneratedContexts()
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var desktop = services.GetRequiredService<IDesktopOracleRunner>();
        var netWasm = services.GetRequiredService<INetWasmOracleRunner>();

        using var built = SourceGenerationFixtureBuild.CreateGeneratedShapeClosure(
            environment,
            processes,
            CilProfile.Debug);
        var expected = desktop.Run(built.Compilation, TestContext.Current.CancellationToken);
        var execution = netWasm.CompileAndRun(built.Compilation, WasmTarget.Wasm32, TestContext.Current.CancellationToken);

        Assert.True(execution.Executed);
        Assert.Equal(expected.Keys.Order(), execution.Observations.Keys.Order());
        foreach (var input in expected.Keys)
        {
            var observation = execution.Observations[input];
            Assert.Equal(OracleObservationKind.Value, observation.Kind);
            Assert.Equal(expected[input].Value, observation.Value);
            Assert.Null(observation.ExceptionType);
        }
    }

}

internal sealed class SourceGenerationFixtureBuild : IDisposable
{
    private const string FixtureProject =
        "tests/end-to-end/stj-source-generation/" +
        "NetWasm.Stj.SourceGeneration.Fixture.csproj";

    private const string FixtureSource =
        "tests/end-to-end/stj-source-generation/SourceGenerationFixture.cs";

    private const string GeneratedShapeClosureFixtureProject =
        "tests/end-to-end/stj-generated-shape-closure/" +
        "NetWasm.Stj.GeneratedShapeClosure.Fixture.csproj";

    private const string GeneratedShapeClosureFixtureSource =
        "tests/end-to-end/stj-generated-shape-closure/" +
        "GeneratedShapeClosureFixture.cs";

    private const string PolymorphismFixtureProject =
        "tests/end-to-end/stj-polymorphism/NetWasm.Stj.Polymorphism.Fixture.csproj";

    private const string PolymorphismFixtureSource =
        "tests/end-to-end/stj-polymorphism/PolymorphismFixture.cs";

    private const string AsyncFixtureProject =
        "tests/end-to-end/stj-source-generation-async/" +
        "NetWasm.Stj.SourceGeneration.Async.Fixture.csproj";

    private const string AsyncFixtureSource =
        "tests/end-to-end/stj-source-generation-async/SourceGenerationAsyncFixture.cs";

    private const string RegexFixtureProject =
        "tests/end-to-end/regex-source-generation/" +
        "NetWasm.Regex.SourceGeneration.Fixture.csproj";

    private const string RegexFixtureSource =
        "tests/end-to-end/regex-source-generation/SourceGenerationFixture.cs";

    private const string RegexFallbackFixtureProject =
        "tests/end-to-end/regex-source-generation-fallback/" +
        "NetWasm.Regex.SourceGeneration.Fallback.Fixture.csproj";

    private const string RegexFallbackFixtureSource =
        "tests/end-to-end/regex-source-generation-fallback/" +
        "SourceGenerationFallbackFixture.cs";

    private const string RegexContractsFixtureProject =
        "tests/end-to-end/regex-source-generation-contracts/" +
        "NetWasm.Regex.SourceGeneration.Contracts.Fixture.csproj";

    private const string RegexContractsFixtureSource =
        "tests/end-to-end/regex-source-generation-contracts/" +
        "SourceGenerationContractsFixture.cs";

    private SourceGenerationFixtureBuild(
        string directory,
        CorpusCompilation compilation,
        string generatedText)
    {
        Directory = directory;
        Compilation = compilation;
        GeneratedText = generatedText;
    }

    private string Directory { get; }

    public CorpusCompilation Compilation { get; }

    public string GeneratedText { get; }

    public static SourceGenerationFixtureBuild Create(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile,
        string targetFramework = "net10.0") => Create(
            environment,
            processes,
            profile,
            "netwasm-stj-source-generation",
            FixtureProject,
            FixtureSource,
            "NetWasm.Stj.SourceGeneration.Fixture.dll",
            "StjSourceGeneration",
            "NetWasm.Tests.StjSourceGeneration.Fixture",
            [
                "partial class FixtureJsonContext",
                "Envelope",
                "int?",
                "FixtureKind",
                "List<int>",
                "Dictionary<string, int?>",
                "Nested.Pair",
                "MarkerConverter",
            ],
            requiresReactor: false,
            targetFramework: targetFramework);

    public static SourceGenerationFixtureBuild CreatePolymorphism(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => Create(
            environment,
            processes,
            profile,
            "netwasm-stj-polymorphism",
            PolymorphismFixtureProject,
            PolymorphismFixtureSource,
            "NetWasm.Stj.Polymorphism.Fixture.dll",
            "StjPolymorphism",
            "NetWasm.Tests.StjPolymorphism.Fixture",
            [
                "partial class PolymorphismJsonContext",
                "JsonDerivedType",
                "Household",
            ],
            requiresReactor: false,
            inputs: [0, 1, 2, 3],
            targetFramework: "net11.0");

    public static SourceGenerationFixtureBuild CreateGeneratedShapeClosure(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => Create(
            environment,
            processes,
            profile,
            "netwasm-stj-generated-shape-closure",
            GeneratedShapeClosureFixtureProject,
            GeneratedShapeClosureFixtureSource,
            "NetWasm.Stj.GeneratedShapeClosure.Fixture.dll",
            "StjGeneratedShapeClosure",
            "NetWasm.Tests.StjGeneratedShapeClosure.Fixture",
            [
                "partial class GeneratedMixedContext",
                "partial class JsonTestContext",
                "partial class NamedJsonTestContext",
                "GeneratedMixedModel",
                "ExtensionEnvelope",
            ],
            requiresReactor: true,
            inputs: [0],
            wasmEntryMethod: "Run");

    public static SourceGenerationFixtureBuild CreateRegex(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => Create(
            environment,
            processes,
            profile,
            "netwasm-regex-source-generation",
            RegexFixtureProject,
            RegexFixtureSource,
            "NetWasm.Regex.SourceGeneration.Fixture.dll",
            "RegexSourceGeneration",
            "NetWasm.Tests.RegexSourceGeneration.Fixture",
            [
                "GeneratedPatterns",
                "GenericContainer",
                "RunnerFactory",
                "TryFindNextPossibleStartingPosition",
                "TryMatchAtCurrentPosition",
            ],
            requiresReactor: true,
            inputs: [0, 1, 2, 3, 4, 5, 6, 7],
            wasmEntryMethod: "Run",
            usesStjDependencies: false,
            usesRegexDependencies: true);

    public static SourceGenerationFixtureBuild CreateRegexFallback(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => Create(
            environment,
            processes,
            profile,
            "netwasm-regex-source-generation-fallback",
            RegexFallbackFixtureProject,
            RegexFallbackFixtureSource,
            "NetWasm.Regex.SourceGeneration.Fallback.Fixture.dll",
            "RegexSourceGenerationFallback",
            "NetWasm.Tests.RegexSourceGeneration.FallbackFixture",
            [
                "GeneratedFallbackPatterns",
                "A custom Regex-derived type could not be generated",
            ],
            requiresReactor: true,
            inputs: [0, 1, 2],
            wasmEntryMethod: "Run",
            usesStjDependencies: false,
            usesRegexDependencies: true);

    public static SourceGenerationFixtureBuild CreateRegexContracts(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => Create(
            environment,
            processes,
            profile,
            "netwasm-regex-source-generation-contracts",
            RegexContractsFixtureProject,
            RegexContractsFixtureSource,
            "NetWasm.Regex.SourceGeneration.Contracts.Fixture.dll",
            "RegexSourceGenerationContracts",
            "NetWasm.Tests.RegexSourceGeneration.ContractsFixture",
            ["RunnerFactory", "partial class Patterns"],
            requiresReactor: true,
            inputs: [.. Enumerable.Range(0, 43)],
            wasmEntryMethod: "Run",
            usesStjDependencies: false,
            usesRegexDependencies: true,
            targetFramework: "net11.0");

    public static SourceGenerationFixtureBuild CreateAsync(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => Create(
            environment,
            processes,
            profile,
            "netwasm-stj-source-generation-async",
            AsyncFixtureProject,
            AsyncFixtureSource,
            "NetWasm.Stj.SourceGeneration.Async.Fixture.dll",
            "StjSourceGenerationAsync",
            "NetWasm.Tests.StjSourceGeneration.AsyncFixture",
            [
                "partial class AsyncFixtureJsonContext",
                "AsyncEnvelope",
                "IAsyncEnumerable<int>",
                "List<int>",
                "Dictionary<string, int?>",
            ],
            requiresReactor: true,
            wasmEntryMethod: "RunAsync",
            callbackEntry: true);

    public static SourceGenerationFixtureBuild CreateAsyncPipeRoundTrip(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => Create(
            environment,
            processes,
            profile,
            "netwasm-stj-source-generation-async-pipe",
            AsyncFixtureProject,
            AsyncFixtureSource,
            "NetWasm.Stj.SourceGeneration.Async.Fixture.dll",
            "StjSourceGenerationAsyncPipe",
            "NetWasm.Tests.StjSourceGeneration.AsyncFixture",
            [
                "partial class AsyncFixtureJsonContext",
                "AsyncEnvelope",
                "int?",
            ],
            requiresReactor: true,
            inputs: [10000, 10001],
            wasmEntryMethod: "RunPipeRoundTripAsync",
            callbackEntry: true);

    public static SourceGenerationFixtureBuild CreateAsyncStreamRoundTrip(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => CreateAsyncSlice(
            environment,
            processes,
            profile,
            "stream",
            "RunStreamRoundTripAsync");

    public static SourceGenerationFixtureBuild CreateAsyncSequenceRoundTrip(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => CreateAsyncSlice(
            environment,
            processes,
            profile,
            "sequence",
            "RunSequenceRoundTripAsync");

    public static SourceGenerationFixtureBuild CreateAsyncSequenceFailures(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile) => CreateAsyncSlice(
            environment,
            processes,
            profile,
            "sequence-failures",
            "RunSequenceFailuresAsync");

    private static SourceGenerationFixtureBuild CreateAsyncSlice(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile,
        string slice,
        string entryMethod) => Create(
            environment,
            processes,
            profile,
            "netwasm-stj-source-generation-async-" + slice,
            AsyncFixtureProject,
            AsyncFixtureSource,
            "NetWasm.Stj.SourceGeneration.Async.Fixture.dll",
            "StjSourceGenerationAsync" + slice,
            "NetWasm.Tests.StjSourceGeneration.AsyncFixture",
            [
                "partial class AsyncFixtureJsonContext",
                "AsyncEnvelope",
                "IAsyncEnumerable<int>",
            ],
            requiresReactor: true,
            inputs: [2],
            wasmEntryMethod: entryMethod,
            callbackEntry: true);

    private static SourceGenerationFixtureBuild Create(
        CompilerCorrectnessEnvironment environment,
        IQualifiedProcessRunner processes,
        CilProfile profile,
        string temporaryDirectoryName,
        string fixtureProject,
        string fixtureSource,
        string assemblyFileName,
        string fixtureName,
        string fixtureNamespace,
        ImmutableArray<string> requiredGeneratedMetadata,
        bool requiresReactor,
        ImmutableArray<int> inputs = default,
        string? wasmEntryMethod = null,
        bool callbackEntry = false,
        bool usesStjDependencies = true,
        bool usesRegexDependencies = false,
        string targetFramework = "net10.0")
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(processes);

        var directory = Path.Combine(
            Path.GetTempPath(),
            temporaryDirectoryName,
            $"{profile}-{Guid.NewGuid():N}");
        var outputBase = Path.Combine(directory, "bin") + Path.DirectorySeparatorChar;
        var intermediateBase = Path.Combine(directory, "obj") + Path.DirectorySeparatorChar;
        var generated = Path.Combine(intermediateBase, "generated");
        System.IO.Directory.CreateDirectory(directory);

        var projectPath = Path.Combine(environment.RepositoryRoot, fixtureProject);
        var process = processes.Run(new(
            environment.DotNetPath,
            [
                "build",
                projectPath,
                "--configuration",
                profile.ToString(),
                "--nologo",
                "--verbosity:minimal",
                "/p:BaseOutputPath=" + outputBase,
                "/p:BaseIntermediateOutputPath=" + intermediateBase,
                // A fixture project may take its target framework from this (restore ignores a global TargetFramework).
                "/p:StjFixtureTargetFramework=" + targetFramework,
            ],
            environment.ProcessTimeout));
        if (!process.Succeeded)
        {
            throw new InvalidOperationException(
                $"STJ source-generation host build failed for {profile}: " +
                $"completion={process.Completion}, exit={process.ExitCode}, " +
                process.StandardOutput + process.StandardError,
                process.LaunchException);
        }

        var generatedFiles = System.IO.Directory.EnumerateFiles(
                generated,
                "*.g.cs",
                SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();
        var generatedText = string.Join(
            Environment.NewLine,
            generatedFiles.Select(File.ReadAllText));
        if (generatedFiles.Length == 0 || requiredGeneratedMetadata.Any(
                token => !generatedText.Contains(token, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "ordinary SDK source generation did not emit the required metadata");
        }

        var outputDirectory = Path.Combine(outputBase, profile.ToString(), targetFramework);
        var assemblyPath = Path.Combine(
            outputDirectory,
            assemblyFileName);
        var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
        RequireFile(assemblyPath, "host assembly");
        RequireFile(pdbPath, "host symbols");

        var source = File.ReadAllText(Path.Combine(environment.RepositoryRoot, fixtureSource));
        var compilationDirectory = Path.Combine(directory, "compilation");
        System.IO.Directory.CreateDirectory(compilationDirectory);
        File.WriteAllText(
            Path.Combine(compilationDirectory, fixtureName + ".cs"),
            source);

        var netWasmReferences = CreateNetWasmReferences(
            environment.RepositoryRoot,
            usesStjDependencies,
            usesRegexDependencies);
        var fixture = new CorpusFixture(
            fixtureName,
            fixtureNamespace,
            source,
            inputs.IsDefault ? [-2, 0, 1, 3] : inputs)
        {
            ExecuteWasm64 = true,
            EmitStackTrace = true,
            ExposesLegacyTrace = false,
            NetWasmReferencePaths = netWasmReferences,
            OracleMode = OracleMode.SameSource,
            SameSourceReason =
                "the desktop host is built by the installed SDK source generator, " +
                "while NetWasm uses its compatibility framework assemblies",
            ReferenceAssemblyAliases = CreateReferenceAssemblyAliases(
                usesStjDependencies,
                usesRegexDependencies),
            RequiresReactor = requiresReactor,
            // System.Text.Json reads an enum's integer form through a regular expression with a match timeout, which
            // reads the monotonic clock, as an application's would.
            PlatformWorld = true,
            // The desktop oracle runs the synchronous form of a callback-lifted entry.
            DesktopEntryMethod = callbackEntry ? wasmEntryMethod![..^"Async".Length] : "Run",
            WasmEntryMethod = wasmEntryMethod ?? "Run",
            CallbackEntry = callbackEntry,
        };
        var artifact = new CorpusArtifact(
            assemblyPath,
            pdbPath,
            Hash(assemblyPath),
            Hash(pdbPath),
            environment.SdkVersion,
            [
                "dotnet",
                "build",
                fixtureProject,
                "--configuration",
                profile.ToString(),
            ]);
        return new(
            directory,
            new CorpusCompilation(fixture, profile, artifact, artifact, compilationDirectory),
            generatedText);

    }

    public void Dispose()
    {
        if (System.IO.Directory.Exists(Directory))
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }

    internal static ImmutableArray<string> CreateNetWasmReferences(
        string root,
        bool usesStjDependencies,
        bool usesRegexDependencies)
    {
        var references = ImmutableArray.CreateBuilder<string>();
        if (usesStjDependencies)
        {
            references.AddRange(new[]
            {
                ResolveCompatibilityReference(root, "System.Text.Json.dll"),
                ResolveCompatibilityReference(root, "System.Memory.dll"),
                ResolveCompatibilityReference(root, "System.Text.Encodings.Web.dll"),
                ResolveCompatibilityReference(root, "System.IO.Pipelines.dll"),
            });
        }

        if (usesRegexDependencies)
        {
            references.Add(ResolveCompatibilityReference(root, "System.Text.RegularExpressions.dll"));
        }

        foreach (var path in references)
        {
            RequireFile(path, "NetWasm source-generation reference");
        }

        return references.ToImmutable();
    }

    // NetWasm.App's implementation, as src/NetWasm.App.Runtime collects it for the SDK.
    private static string ResolveCompatibilityReference(string repositoryRoot, string assembly) =>
        Path.Combine(repositoryRoot, "src", "NetWasm.App.Runtime", "bin", "Release", "net10.0", "framework", assembly);

    private static ImmutableDictionary<string, string> CreateReferenceAssemblyAliases(
        bool usesStjDependencies,
        bool usesRegexDependencies)
    {
        var aliases = ImmutableDictionary<string, string>.Empty
            .Add("System.Private.CoreLib", "NetWasm.CoreLib")
            .Add("System.Runtime", "NetWasm.CoreLib")
            .Add("System.Reflection", "NetWasm.CoreLib")
            .Add("System.Text", "NetWasm.CoreLib")
            .Add("System.Runtime.CompilerServices.Unsafe", "NetWasm.CoreLib");
        aliases = usesStjDependencies
            ? aliases
                .Add("System.Buffers", "System.Memory")
                .Add("System.Memory", "System.Memory")
                .Add("System.Text.Json", "System.Text.Json")
                .Add("System.Text.Encodings.Web", "System.Text.Encodings.Web")
                .Add("System.IO.Pipelines", "System.IO.Pipelines")
            : aliases.Add("System.Buffers", "NetWasm.CoreLib");
        return usesRegexDependencies
            ? aliases.Add("System.Text.RegularExpressions", "System.Text.RegularExpressions")
            : aliases;
    }

    private static string Hash(string path) => Convert.ToHexString(
        SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    private static void RequireFile(string path, string description)
    {
        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                $"required {description} is missing: {path}. " +
                "Build the corresponding NetWasm compatibility project first.");
        }
    }
}
