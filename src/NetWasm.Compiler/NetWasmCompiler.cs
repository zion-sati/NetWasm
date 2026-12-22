// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Emission;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Loading;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler;

public interface INetWasmCompiler
{
    CompilationResult Compile(CompilerOptions options);
}

internal sealed class NetWasmCompilationPipeline(
    ICompilationPipelineExecutor executor) : INetWasmCompiler
{
    private readonly ICompilationPipelineExecutor _executor = executor ??
        throw new ArgumentNullException(nameof(executor));

    public CompilationResult Compile(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return _executor.Execute(options).Full ??
            throw new InvalidOperationException("A full compile was served from the last compile.");
    }
}

public static class NetWasmCompilerServiceCollectionExtensions
{
    public static IServiceCollection AddNetWasmCompiler(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddCompilerLoading();
        services.AddCompilerControlFlow();
        services.AddCompilerAnalysis();
        services.AddCompilerLayout();
        services.AddCompilerGarbageCollection();
        services.AddCompilerEmission();
        services.AddCompilerDiagnostics();
        services.AddCompilerValidation();
        services.AddCompilerSymbols();
        services.AddCompilerStackTraces();
        services.AddCompilerInterop();
        services.AddCompilerEntryPoints();
        services.AddCompilerComponentModel();
        services.AddCompilerPipeline();
        services.AddSingleton<INetWasmCompiler>(static services =>
            new LargeStackCompilationDecorator(
                new CompilerDiagnosticCompilationDecorator(
                    services.GetRequiredService<NetWasmCompilationPipeline>(),
                    services.GetRequiredService<ILogger<CompilerDiagnosticCompilationDecorator>>(),
                    services.GetRequiredService<ICompilerDiagnosticLogPathResolver>()),
                services.GetRequiredService<CompilerParallelism>(),
                services.GetRequiredService<ILargeStackWorkRunner>()));
        return services;
    }

    // A compiler process (nwc) returns the collector's committed memory throughout each compile, where a host that
    // keeps its own memory policy, and so composes the compiler without this, leaves it to the host.
    public static IServiceCollection WatchCompilerMemory(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Replace(ServiceDescriptor.Singleton<NetWasm.Compiler.Diagnostics.ICompilerMemoryWatch>(static provider =>
            new NetWasm.Compiler.Diagnostics.PollingCompilerMemoryWatch(
                provider.GetRequiredService<NetWasm.Compiler.Diagnostics.ICompilerMemoryReleaser>(),
                provider.GetRequiredService<TimeProvider>())));
        return services;
    }
}
