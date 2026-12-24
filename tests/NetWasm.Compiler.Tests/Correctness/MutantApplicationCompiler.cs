// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

// Does what the compiler host does with a request, in this process, with a method optimizer that is wrong on purpose.
internal sealed class MutantApplicationCompiler(
    Func<IManagedMethodOptimizer, ICalledMethodResolver, IManagedMethodOptimizer> mutate) : ICorpusApplicationCompiler
{
    private static readonly JsonSerializerOptions ManifestOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public CorpusCompilerResponse Compile(
        CorpusCompilation compilation, CorpusCompilerRequest request, CancellationToken cancellationToken = default)
    {
        var services = new ServiceCollection().AddNetWasmCompiler();
        var optimizers = services.Last(static service => service.ServiceType == typeof(IManagedMethodOptimizerFactory));
        services.AddSingleton(provider => MutatedOptimizerFactory.Around(
            (IManagedMethodOptimizerFactory)ActivatorUtilities.CreateInstance(provider, optimizers.ImplementationType!), mutate));
        using var provider = services.BuildServiceProvider();
        var result = provider.GetRequiredService<INetWasmCompiler>().Compile(new CompilerOptions(
            request.EntryAssemblyPath, request.ReferencePaths, request.EntryTypeName, request.EntryMethodName, request.Exports,
            request.Target, ReferenceAssemblyAliases: request.ReferenceAssemblyAliases, EntryPointKind: request.EntryPointKind,
            Optimization: request.Optimization,
            OptimizationOverrides: new WasmOptimizationOverrides(
                StartupSnapshot: request.Optimization is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
                    ? ManagedStartupSnapshot.Enabled
                    : ManagedStartupSnapshot.Auto,
                CheckedMode: request.CheckedMode)));
        File.WriteAllBytes(request.ModulePath, result.ApplicationModule);
        RuntimeLayoutFiles.Write(request.RuntimeLayoutPath!, result, request.Target);
        File.WriteAllBytes(request.InteropManifestPath!, JsonSerializer.SerializeToUtf8Bytes(
            result.InteropManifest, ManifestOptions));
        return new(ImmutableDictionary<int, string>.Empty,
            Convert.ToHexString(SHA256.HashData(result.ApplicationModule)).ToLowerInvariant(), result.StaticDataEnd);
    }
}

// The compiler's optimizer factory, each optimizer it creates changed.
public class MutatedOptimizerFactory : DispatchProxy
{
    private IManagedMethodOptimizerFactory _inner = null!;
    private Func<IManagedMethodOptimizer, ICalledMethodResolver, IManagedMethodOptimizer> _mutate = null!;

    internal static IManagedMethodOptimizerFactory Around(
        IManagedMethodOptimizerFactory inner, Func<IManagedMethodOptimizer, ICalledMethodResolver, IManagedMethodOptimizer> mutate)
    {
        var proxy = Create<IManagedMethodOptimizerFactory, MutatedOptimizerFactory>();
        ((MutatedOptimizerFactory)(object)proxy)._inner = inner;
        ((MutatedOptimizerFactory)(object)proxy)._mutate = mutate;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var result = targetMethod!.Invoke(_inner, BindingFlags.DoNotWrapExceptions, null, args, null);
        return result is IManagedMethodOptimizer optimizer ? _mutate(optimizer, args!.OfType<ICalledMethodResolver>().Single()) : result;
    }
}
