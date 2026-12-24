// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Raw;

public sealed class RawRuntimeBindingPlanner(
    IWitDocumentReader documents,
    IRawWitImportCatalogBuilder catalogs,
    IRawWitBindingPlanBuilder plans,
    IRawFinalImportSignatureValidator signatures,
    IWitWorldSelector worldSelector) : IRawRuntimeBindingPlanner
{
    private readonly IWitDocumentReader _documents = documents ??
        throw new ArgumentNullException(nameof(documents));
    private readonly IRawWitImportCatalogBuilder _catalogs = catalogs ??
        throw new ArgumentNullException(nameof(catalogs));
    private readonly IRawWitBindingPlanBuilder _plans = plans ??
        throw new ArgumentNullException(nameof(plans));
    private readonly IRawFinalImportSignatureValidator _signatures = signatures ??
        throw new ArgumentNullException(nameof(signatures));
    private readonly IWitWorldSelector _worldSelector = worldSelector ??
        throw new ArgumentNullException(nameof(worldSelector));

    public RawValidatedBindingPlan Plan(RawValidatedBindingPlan application, string runtimeWitPath, string? runtimeWorld)
    {
        var runtimeDocument = _documents.Read(runtimeWitPath, runtimeWorld);
        ArgumentNullException.ThrowIfNull(runtimeDocument);
        var runtimeCatalog = _catalogs.Build(
            runtimeDocument,
            _worldSelector.SelectWorld(runtimeDocument, runtimeWorld),
            application.Plan.Selection.Catalog.Target);
        var applicationBindings = application.Plan.Selection.WitImports.ToImmutableHashSet();
        var runtimeObserved = application.ObservedImports
            .Where(import => runtimeCatalog.Imports.ContainsKey(import.Identity)
                && !applicationBindings.Contains(import.Identity))
            .ToImmutableArray();
        var runtimePlan = _plans.Build(new(
            runtimeCatalog,
            [.. runtimeObserved.Select(import => import.Identity)],
            ImmutableHashSet<RawCanonicalImportIdentity>.Empty,
            ImmutableHashSet<RawCanonicalImportIdentity>.Empty));
        return _signatures.Validate(new(
            runtimePlan,
            [],
            [],
            runtimeObserved));
    }
}
