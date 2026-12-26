// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationAnalysisBuilder(
    IProgramReachabilityBuilder reachability,
    IReachabilityInvariantValidator reachabilityInvariants,
    IComponentReachabilityValidator componentReachability,
    IPlainCoreModuleValidator plainCoreModules,
    IReceiverProverFactory receivers,
    IUnlinkedNativeImportReporter unlinkedNativeImports,
    IMissingMemberReporter missingMembers,
    IJavaScriptHostRequirementReporter javaScriptHostRequirements,
    IUnplannedAttributeQueryReporter unplannedAttributeQueries,
    IGenericRecursionReporter genericRecursion,
    IUndefinedUnsafeAccessorReporter undefinedAccessors,
    IUntypedDelegateMarshallingReporter untypedDelegates,
    IYoungConstructorProverFactory youngConstructors,
    ICompilerReceiverFlowReportWriter receiverFlowReports,
    ICompilerValueSetReportWriter valueSetReports,
    IJsonEnumMemberNameValidator jsonEnumMemberNames,
    IFieldAttributeDescriptorReaderFactory fieldAttributes) : ICompilationAnalysisBuilder
{
    private readonly IProgramReachabilityBuilder _reachability = reachability ??
        throw new ArgumentNullException(nameof(reachability));
    private readonly ICompilerValueSetReportWriter _valueSetReports =
        valueSetReports ?? throw new ArgumentNullException(nameof(valueSetReports));
    private readonly ICompilerReceiverFlowReportWriter _receiverFlowReports =
        receiverFlowReports ?? throw new ArgumentNullException(nameof(receiverFlowReports));
    private readonly IJsonEnumMemberNameValidator _jsonEnumMemberNames =
        jsonEnumMemberNames ?? throw new ArgumentNullException(nameof(jsonEnumMemberNames));
    private readonly IFieldAttributeDescriptorReaderFactory _fieldAttributes =
        fieldAttributes ?? throw new ArgumentNullException(nameof(fieldAttributes));
    private readonly IReachabilityInvariantValidator _reachabilityInvariants =
        reachabilityInvariants ?? throw new ArgumentNullException(nameof(reachabilityInvariants));
    private readonly IComponentReachabilityValidator _componentReachability =
        componentReachability ?? throw new ArgumentNullException(nameof(componentReachability));
    private readonly IPlainCoreModuleValidator _plainCoreModules =
        plainCoreModules ?? throw new ArgumentNullException(nameof(plainCoreModules));
    private readonly IReceiverProverFactory _receivers = receivers ??
        throw new ArgumentNullException(nameof(receivers));
    private readonly IYoungConstructorProverFactory _youngConstructors = youngConstructors ??
        throw new ArgumentNullException(nameof(youngConstructors));
    private readonly IUnlinkedNativeImportReporter _unlinkedNativeImports = unlinkedNativeImports ??
        throw new ArgumentNullException(nameof(unlinkedNativeImports));
    private readonly IMissingMemberReporter _missingMembers = missingMembers ??
        throw new ArgumentNullException(nameof(missingMembers));
    private readonly IJavaScriptHostRequirementReporter _javaScriptHostRequirements = javaScriptHostRequirements ??
        throw new ArgumentNullException(nameof(javaScriptHostRequirements));
    private readonly IUnplannedAttributeQueryReporter _unplannedAttributeQueries = unplannedAttributeQueries ??
        throw new ArgumentNullException(nameof(unplannedAttributeQueries));
    private readonly IGenericRecursionReporter _genericRecursion = genericRecursion ??
        throw new ArgumentNullException(nameof(genericRecursion));
    private readonly IUndefinedUnsafeAccessorReporter _undefinedAccessors = undefinedAccessors ??
        throw new ArgumentNullException(nameof(undefinedAccessors));
    private readonly IUntypedDelegateMarshallingReporter _untypedDelegates = untypedDelegates ??
        throw new ArgumentNullException(nameof(untypedDelegates));

    public CompilationAnalysis Analyze(
        MetadataCompilationSnapshot metadata,
        CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);

        var reached = _reachability.Reach(metadata, preparation, null);
        var program = reached.Program;
        var types = reached.Types;
        var fields = reached.Fields;
        var methods = reached.Methods;
        var typeClassifier = reached.TypeClassifier;
        var typeDefinitions = reached.TypeDefinitions;
        var identities = reached.Identities;
        var methodInstances = reached.MethodInstances;
        var symbols = reached.Symbols;
        var runtimeIntrinsics = reached.RuntimeIntrinsics;
        var world = preparation.World;
        // Written before the program is validated, so a compile that fails validation (NW1009 for an import the
        // world lacks) still leaves the report that shows how its calls were bound.
        if (preparation.Options is { } options)
        {
            _receiverFlowReports.Write(options, program.ReceiverFlow);
            _valueSetReports.Write(options, program.ValueSets);
        }
        _reachabilityInvariants.Validate(
            methodInstances,
            typeClassifier,
            program,
            runtimeIntrinsics);
        // A plain core module's own rules first: a WASI import it reaches is not the world's.
        _plainCoreModules.Validate(program, preparation.Exports, world, methods, symbols);
        _componentReachability.Validate(
            program,
            preparation.Exports,
            preparation.ComponentContract,
            methods,
            symbols);
        _jsonEnumMemberNames.Validate(program, typeDefinitions, fields,
            _fieldAttributes.Create(metadata, typeDefinitions, identities));
        _unlinkedNativeImports.Report(program, symbols);
        _missingMembers.Report(program);
        _javaScriptHostRequirements.Report(program, symbols, world.JavaScriptHost, preparation.JavaScriptInteropAsError);
        _unplannedAttributeQueries.Report(program);
        _genericRecursion.Report(program);
        _undefinedAccessors.Report(program);
        _untypedDelegates.Report(program, symbols);
        // Whether a method's this can be null depends on every call of it, so its
        // proof waits for the whole program.
        var proven = _receivers.Create(types, fields, methods, methodInstances, symbols,
            preparation.OptimizationSettings.NewObjectNullCheckElimination !=
            NewObjectNullCheckEliminationPolicy.Disabled).Prove(program);
        // Whether a constructor's this is young depends on every way the program reaches it; only a collector with
        // generations, which records stores into old objects, reads it.
        if (preparation.CollectorHasGenerations)
            proven = _youngConstructors.Create(types, fields, methods, methodInstances, symbols).Prove(proven);
        return new CompilationAnalysis(proven);
    }
}
