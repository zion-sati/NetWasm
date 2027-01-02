// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using NetWasm.Compiler;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Testing.CompilerHost;

internal interface ICompilerHostRequestRunner
{
    int Run(CompilationRequest request, string responsePath);
}

internal sealed class CompilerHostApplication(
    INetWasmCompiler compiler,
    IMetadataCompilationLoader metadataLoader,
    ICompilerHostArtifactFormatter artifactFormatter,
    ICompilerHostArtifactWriter artifactWriter,
    ICompilerHostUnitVerification? unitVerification = null) : ICompilerHostRequestRunner
{
    private readonly INetWasmCompiler _compiler =
        compiler ?? throw new ArgumentNullException(nameof(compiler));
    private readonly IMetadataCompilationLoader _metadataLoader =
        metadataLoader ?? throw new ArgumentNullException(nameof(metadataLoader));
    private readonly ICompilerHostArtifactFormatter _artifactFormatter =
        artifactFormatter ?? throw new ArgumentNullException(nameof(artifactFormatter));
    private readonly ICompilerHostArtifactWriter _artifactWriter =
        artifactWriter ?? throw new ArgumentNullException(nameof(artifactWriter));

    // A run may inline methods with try blocks in every program it compiles, which no level does.
    private static bool InlinesProtectedMethods(CompilationRequest request) =>
        request.InlineProtectedMethods || Environment.GetEnvironmentVariable("NETWASM_TEST_INLINE_PROTECTED") == "1";

    public int Run(CompilationRequest request, string responsePath)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(responsePath);
        var adapterStarted = Stopwatch.GetTimestamp();
        var metrics = new CompilerHostMetricsObserver();
        try
        {
            var options = new CompilerOptions(
                request.EntryAssemblyPath,
                request.ReferencePaths,
                request.EntryTypeName,
                request.EntryMethodName,
                request.Exports,
                request.Target,
                request.DiagnosticTracePath,
                WitPath: request.WitPath,
                WitWorld: request.WitWorld,
                SourcePaths: request.SourcePaths,
                ReferenceAssemblyAliases: request.ReferenceAssemblyAliases,
                EmitStackTrace: request.EmitStackTrace,
                EntryPointKind: request.EntryPointKind,
                MetricsObserver: request.CollectCompilerMetrics ? metrics : null,
                IntermediateOutputPath: request.IntermediateOutputPath,
                StructuredDiagnostics: request.StructuredDiagnostics,
                Optimization: request.Optimization,
                // The product leaves the smallest programs, which most fixtures are, without a startup snapshot. Here every
                // program at the speed levels starts from one.
                OptimizationOverrides: new WasmOptimizationOverrides(
                    StartupSnapshot: request.Optimization is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
                        ? ManagedStartupSnapshot.Enabled
                        : ManagedStartupSnapshot.Auto,
                    CheckedMode: request.CheckedMode,
                    InlineProtectedMethods: InlinesProtectedMethods(request)))
            {
                // The dev-loop levels lane (NETWASM_TEST_OPTIMIZATION O0 or None) proves each program reaches the host
                // imports O1 reaches.
                VerifyImportParity = Environment.GetEnvironmentVariable("NETWASM_TEST_OPTIMIZATION") is "O0" or "None",
                // Every corpus compile checks what a reduction round carries over against a fresh selection.
                VerifyRoundReuse = Environment.GetEnvironmentVariable("NETWASM_TEST_VERIFY_ROUND_REUSE") != "0",
                // NETWASM_TEST_VALUE_SET_AUDIT=1 fails a corpus case that runs code no value was found to run.
                ValueSetAudit = Environment.GetEnvironmentVariable("NETWASM_TEST_VALUE_SET_AUDIT") == "1",
                // NETWASM_TEST_HOT_RELOAD=1 makes every O0 corpus compile a hot-reload build of its own program's assembly.
                HotReloadAssemblies = Environment.GetEnvironmentVariable("NETWASM_TEST_HOT_RELOAD") == "1" &&
                    request.Optimization == NetWasm.Compiler.ComponentModel.FinalWasmOptimization.O0
                        ? [Path.GetFileNameWithoutExtension(request.EntryAssemblyPath)]
                        : [],
                FeatureSwitches = request.FeatureSwitches ?? ImmutableDictionary<string, bool>.Empty,
                CallReplacements = request.CallReplacementsPath is { } list
                    ? new CallReplacementListReader().Read(File.ReadAllText(list), list)
                    : [],
                Collector = request.GarbageCollector is { } collector
                    ? RuntimeCollector.Named(collector) ??
                        throw new InvalidOperationException($"'{collector}' names no collector")
                    : null,
            };
            var result = _compiler.Compile(options);
            _artifactWriter.Write(_artifactFormatter.Format(request, result));
            unitVerification?.Verify(options, result.ApplicationModule);

            using var metadata = request.ReferenceAssemblyAliases.Count == 0
                ? _metadataLoader.Load(request.EntryAssemblyPath, request.ReferencePaths)
                : _metadataLoader.Load(
                    request.EntryAssemblyPath,
                    request.ReferencePaths,
                    request.ReferenceAssemblyAliases);
            var typeNames = result.Layouts.TypeDescriptors.ToImmutableDictionary(
                descriptor => descriptor.TypeId.Value,
                descriptor => metadata.Snapshot.Types
                    .Single(type => type.Key == descriptor.Type)
                    .FullName);
            var adapterDuration = Stopwatch.GetElapsedTime(adapterStarted);
            File.WriteAllText(responsePath, JsonSerializer.Serialize(new CompilationResponse(
                typeNames,
                Convert.ToHexString(SHA256.HashData(result.ApplicationModule))
                    .ToLowerInvariant(),
                result.StaticDataEnd,
                adapterDuration,
                CreateAdapterTiming(adapterDuration, metrics.Report),
                metrics.Report)));
            return 0;
        }
        catch (CompilerException exception) when (request.CaptureDiagnostic)
        {
            var adapterDuration = Stopwatch.GetElapsedTime(adapterStarted);
            File.WriteAllText(responsePath, JsonSerializer.Serialize(
                new CapturedDiagnosticResponse(
                    (int)exception.Diagnostic.Code,
                    exception.Diagnostic.Message,
                    exception.Diagnostic.Method,
                    exception.Diagnostic.IlOffset,
                    adapterDuration,
                    CreateAdapterTiming(adapterDuration, metrics.Report),
                    metrics.Report)));
            return 0;
        }
        catch (Exception exception)
        {
            var adapterDuration = Stopwatch.GetElapsedTime(adapterStarted);
            File.WriteAllText(responsePath, JsonSerializer.Serialize(
                new FailedCompilationResponse(
                    exception is OperationCanceledException
                        ? CompilerMetricsOutcome.Canceled
                        : CompilerMetricsOutcome.Failed,
                    adapterDuration,
                    CreateAdapterTiming(adapterDuration, metrics.Report),
                    metrics.Report)));
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static CompilerAdapterTiming? CreateAdapterTiming(
        TimeSpan adapterDuration,
        CompilerMetricsReport? compilerMetrics) =>
        compilerMetrics is null
            ? null
            : new(
                adapterDuration,
                compilerMetrics.TotalDuration,
                adapterDuration - compilerMetrics.TotalDuration);
}
