// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.StackTraces;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationPreparationBuilder(
    IBaseTypeResolverFactory baseTypes,
    IJavaScriptAsyncBindingResolverFactory asyncBindings,
    IComponentContractResolver contracts,
    IInteropDeclarationValidator interop,
    ICompilationEntryResolver entries,
    IComponentExportMerger exports,
    ITypeFinderFactory typeFinders,
    ITypeDefinitionResolverFactory typeDefinitions,
    ITypeIdentityResolverFactory identities,
    IBaseTypeIdentityResolverFactory baseTypeIdentities,
    IFieldRepositoryFactory fields,
    IMethodRepositoryFactory methods,
    IMethodInstanceResolverFactory methodInstances,
    IMethodFinderFactory methodFinders,
    ISymbolFormatterFactory symbols,
    IStackTraceReachabilityRootProvider stackTraceRoots,
    IManagedExecutableArgumentFactoryResolver argumentFactories,
    IMethodBodyReaderFactory bodies,
    IManagedExecutableExitResolver exits,
    IWasmOptimizationSettingsResolver optimizationSettings,
    Analysis.PlatformServices.IPlatformServiceBindingResolverFactory platformServices,
    IDeclinedJavaScriptBindingReporter declinedJavaScriptBindings) :
    ICompilationPreparationBuilder
{
    // CoreLib's GC.GenerationsSwitch.
    private const string GenerationsSwitch = "NetWasm.Runtime.Generations";

    // CoreLib's RuntimeTypeTable.EditsSwitch.
    private const string EditsSwitch = "NetWasm.Runtime.TakesEdits";

    // The switches decided where a project does not set them. A framework library's messages are then full text, as .NET
    // shows them: Microsoft's assemblies name no default (featuredefault), and an undecided lookup keeps the resource
    // reader, and with it host imports a program without a WIT world cannot have.
    private static readonly ImmutableDictionary<string, bool> DefaultSwitches =
        ImmutableDictionary<string, bool>.Empty.Add("System.Resources.UseSystemResourceKeys", false);

    private readonly IBaseTypeResolverFactory _baseTypes = baseTypes ??
        throw new ArgumentNullException(nameof(baseTypes));
    private readonly IJavaScriptAsyncBindingResolverFactory _asyncBindings = asyncBindings ??
        throw new ArgumentNullException(nameof(asyncBindings));
    private readonly IComponentContractResolver _contracts = contracts ??
        throw new ArgumentNullException(nameof(contracts));
    private readonly IDeclinedJavaScriptBindingReporter _declinedJavaScriptBindings = declinedJavaScriptBindings ??
        throw new ArgumentNullException(nameof(declinedJavaScriptBindings));
    private readonly IInteropDeclarationValidator _interop = interop ??
        throw new ArgumentNullException(nameof(interop));
    private readonly ICompilationEntryResolver _entries = entries ??
        throw new ArgumentNullException(nameof(entries));
    private readonly IComponentExportMerger _exports = exports ??
        throw new ArgumentNullException(nameof(exports));
    private readonly ITypeFinderFactory _typeFinders = typeFinders ??
        throw new ArgumentNullException(nameof(typeFinders));
    private readonly ITypeDefinitionResolverFactory _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeIdentityResolverFactory _identities = identities ??
        throw new ArgumentNullException(nameof(identities));
    private readonly IBaseTypeIdentityResolverFactory _baseTypeIdentities = baseTypeIdentities ??
        throw new ArgumentNullException(nameof(baseTypeIdentities));
    private readonly IFieldRepositoryFactory _fields = fields ??
        throw new ArgumentNullException(nameof(fields));
    private readonly IMethodRepositoryFactory _methods = methods ??
        throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolverFactory _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly IMethodFinderFactory _methodFinders = methodFinders ??
        throw new ArgumentNullException(nameof(methodFinders));
    private readonly ISymbolFormatterFactory _symbols = symbols ??
        throw new ArgumentNullException(nameof(symbols));
    private readonly IStackTraceReachabilityRootProvider _stackTraceRoots =
        stackTraceRoots ?? throw new ArgumentNullException(nameof(stackTraceRoots));
    private readonly IManagedExecutableArgumentFactoryResolver _argumentFactories =
        argumentFactories ?? throw new ArgumentNullException(nameof(argumentFactories));
    private readonly IMethodBodyReaderFactory _bodies =
        bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IManagedExecutableExitResolver _exits =
        exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly IWasmOptimizationSettingsResolver _optimizationSettings =
        optimizationSettings ?? throw new ArgumentNullException(nameof(optimizationSettings));
    private readonly Analysis.PlatformServices.IPlatformServiceBindingResolverFactory _platformServices =
        platformServices ?? throw new ArgumentNullException(nameof(platformServices));

    public CompilationPreparation Prepare(
        MetadataCompilationSnapshot metadata,
        CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(options);

        var types = _typeFinders.Create(metadata);
        var typeDefinitions = _typeDefinitions.Create(metadata);
        var identities = _identities.Create(metadata);
        var baseTypeIdentities = _baseTypeIdentities.Create(metadata);
        var fields = _fields.Create(metadata);
        var methods = _methods.Create(metadata);
        var methodInstances = _methodInstances.Create(metadata);
        var methodFinder = _methodFinders.Create(metadata);
        var symbols = _symbols.Create(metadata);

        var baseTypeResolver = _baseTypes.Create(types, identities, baseTypeIdentities);
        var componentContract = _contracts.Resolve(metadata, symbols, options);
        var asyncBindingResolver = _asyncBindings.Create(
            types,
            typeDefinitions,
            identities,
            fields,
            methods,
            methodInstances,
            symbols);
        _interop.Validate(metadata, typeDefinitions, baseTypeResolver, methods, symbols);
        _declinedJavaScriptBindings.Report(metadata, symbols,
            options.UseJavaScriptExportBoundary || options.WitPath is null);
        var entry = _entries.Resolve(metadata, methodFinder, symbols, options);
        var exports = _exports.Merge(
            entry.Exports,
            componentContract,
            options.Target);
        var argumentFactory = entry.EntryPoint is { } entryPoint
            ? _argumentFactories.Resolve(options.EntryPointKind, entryPoint, types, methods, _bodies.Create(metadata))
            : null;
        var exit = entry.EntryPoint is { } exitingEntryPoint
            ? _exits.Resolve(options.EntryPointKind, exitingEntryPoint.Signature.ReturnType, types, methods)
            : null;
        var reachabilityRoots = _stackTraceRoots.Provide(
            options.EmitStackTrace,
            types,
            fields,
            methods);
        foreach (var root in new[] { argumentFactory, exit })
        {
            if (root is { } method)
            {
                reachabilityRoots = reachabilityRoots with
                {
                    Methods = reachabilityRoots.Methods.Add(method),
                };
            }
        }
        var namedCallbacks = metadata.Methods
            .Where(method => method.NativeCallback?.EntryPoint is not null)
            .Select(method => method.Key);
        // The receiver flow audit fails through CoreLib's ReceiverFlowAudit.Fail(string, int).
        var auditFailure = options.ReceiverFlowAudit
            ? types.FindType("System.Runtime.CompilerServices.ReceiverFlowAudit", "the receiver flow audit").Methods.Select(methods.GetMethod)
                .ContractMember(static method => method.Name == "Fail",
                    "System.Runtime.CompilerServices.ReceiverFlowAudit", "Fail").Key
            : (EntityKey?)null;
        if (auditFailure is { } failure) namedCallbacks = namedCallbacks.Append(failure);
        reachabilityRoots = reachabilityRoots with
        {
            InvokedMethods =
            [
                .. reachabilityRoots.InvokedMethods
                    .Concat(namedCallbacks)
                    .Distinct(),
            ],
        };
        var settings = _optimizationSettings.Resolve(options.Optimization, options.OptimizationOverrides);
        var world = PlatformWorldCapabilities.From(
            componentContract,
            WasmTargetLayout.For(options.Target).AddressSize,
            options.UseJavaScriptExportBoundary || options.WitPath is null) with
        {
            HostEventLoop = options.UseJavaScriptExportBoundary,
            HostFilesCanComeLater = options.UseJavaScriptExportBoundary && !options.HostFilesAnswerAtOnce,
            HostTakesOutput = options.UseJavaScriptExportBoundary && options.HostTakesOutput,
            HostGivesSymbols = options.UseJavaScriptExportBoundary && options.HostGivesSymbols,
            Barebones = options.Barebones,
            // CoreLib's type-names switch follows NetWasmTypeNames, so a program built without names carries no
            // loader for them.
            // CoreLib's generations switch follows the collector, so GC.MaxGeneration is a constant and a program
            // for a collector without generations asks the runtime nothing about them.
            FeatureSwitches = DefaultSwitches.SetItems(options.FeatureSwitches)
                .SetItem(Symbols.TypeNamesFeatureSwitch.Name, options.EmitTypeNames)
                .SetItem(GenerationsSwitch, options.Collector?.HasGenerations ?? false)
                // Only a program that an edit can change has types that are not to be found any more.
                .SetItem(EditsSwitch, settings.ProgramTypes == ProgramTypesPolicy.Open)
                // NetWasm.Splitting.LazyModule asks the host for pieces only in a build that cuts them.
                .SetItem(Splitting.CodeSplittingPartitioner.FeatureSwitch, options.CodeSplitting),
            RuntimeProperties = options.RuntimeProperties,
        };
        if (options.PlainCoreModule)
        {
            if (componentContract.IsEmpty || options.EntryPointKind != CompilerEntryPointKind.Library)
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.ComponentContract,
                    "a plain core module is a library build of a selected WIT world"));
            }
        }
        // Neither module has a runtime world to call: a plain core module calls only its WIT world, and a barebones one only what it
        // declares.
        if (options.PlainCoreModule || options.Barebones)
        {
            world = world with
            {
                EventLoop = false,
                MonotonicClock = false,
                ProcessExit = false,
                HostEventLoop = false,
                HostFilesCanComeLater = false,
                HostTakesOutput = false,
                HostGivesSymbols = false,
                Wasi = false,
            };
        }
        return new CompilationPreparation(
            componentContract,
            entry,
            exports,
            reachabilityRoots,
            argumentFactory,
            exit,
            settings,
            world with
            {
                DeclaredPlatform = _platformServices
                    .Create(types, typeDefinitions, identities, methods, methodInstances, symbols, baseTypeResolver)
                    .Resolve(metadata, world.Wasi),
            })
        {
            Options = options,
            InliningExcludedMethods = options.InliningExcludedMethods,
            MissingApiAsError = options.MissingApiAsError,
            JavaScriptInteropAsError = options.JavaScriptInteropAsError,
            ProvesYoungConstructors = options.Collector?.HasGenerations == true,
            ReportsReceiverFlow = options.ReceiverFlowAudit || options.DiagnosticTracePath is not null ||
                options.DiagnosticLogLevel <= NetWasm.Extensions.Logging.LogLevel.Trace,
            ReceiverFlowAuditFailure = auditFailure,
            AuditsValueSets = options.ValueSetAudit,
            VerifiesRoundReuse = options.VerifyRoundReuse,
            ClosureOrderSeed = options.ClosureOrderSeed,
        };
    }
}
