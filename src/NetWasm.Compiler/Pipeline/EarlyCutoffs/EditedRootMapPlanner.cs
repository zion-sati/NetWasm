// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedRootMapPlanner(
    IRootMapAnalyzerFactory analyzers) : IEditedRootMapPlanner
{
    private readonly IRootMapAnalyzerFactory _analyzers = analyzers ?? throw new ArgumentNullException(nameof(analyzers));

    public IReadOnlyDictionary<string, MethodRootMap> Plan(EditedMethods analyzed, WasmMethodLoweringResult lowering,
        IValueLayoutProvider values, UnitAnswers answers, EditedAnswers edited, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(lowering);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(metadata);
        var analyzer = _analyzers.Create(metadata.Types, metadata.Fields, metadata.Methods, values,
            new ReplayLookup<string, DispatchCallSiteModel>(answers, UnitQueryKind.DispatchCallSite, static key => key),
            metadata.TypeClassifier, metadata.TypeDefinitions, severalMayCollect: false);
        var allocating = new ReplayMembership<EntityKey>(answers, UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of);
        var allocatingConstructed = new ReplayMembership<string>(answers, UnitQueryKind.AllocatingConstructedMethod,
            static key => key);
        var rootMaps = new Dictionary<string, MethodRootMap>(StringComparer.Ordinal);
        foreach (var method in analyzed.Methods)
        {
            var map = analyzer.Analyze(new RootMapAnalysisRequest(method.Body, allocating, allocatingConstructed));
            rootMaps[method.Method.CanonicalName] = map;
            edited.ByQuery[(UnitQueryKind.RootMap, ManagedMethodBodyKey.Resolve(lowering.Of(method.Method)))] = new UnitLookup<MethodRootMap>(true, map);
        }
        return rootMaps;
    }
}
