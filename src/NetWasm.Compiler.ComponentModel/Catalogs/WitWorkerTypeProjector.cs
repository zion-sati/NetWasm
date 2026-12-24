// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitWorkerTypeProjector
{
    ImmutableArray<WitWorkerTypeDefinition> Project(
        WitDocument document,
        ImmutableArray<WitWorkerExport> exports);
}

/// <summary>Projects the application type closure without renumbering document-local IDs.</summary>
public sealed class WitWorkerTypeProjector(
    IWitWorkerRootReader roots,
    IWitWorkerTypeClosureWalker closure,
    IWitWorkerHandleValidator handles,
    IWitWorkerTypeDefiner definitions) : IWitWorkerTypeProjector
{
    private readonly IWitWorkerRootReader _roots = roots ??
        throw new ArgumentNullException(nameof(roots));
    private readonly IWitWorkerTypeClosureWalker _closure = closure ??
        throw new ArgumentNullException(nameof(closure));
    private readonly IWitWorkerHandleValidator _handles = handles ??
        throw new ArgumentNullException(nameof(handles));
    private readonly IWitWorkerTypeDefiner _definitions = definitions ??
        throw new ArgumentNullException(nameof(definitions));

    public ImmutableArray<WitWorkerTypeDefinition> Project(
        WitDocument document,
        ImmutableArray<WitWorkerExport> exports)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Types.IsDefault || document.Interfaces.IsDefault || exports.IsDefault)
        {
            throw ComponentException.Invalid("WIT worker type projection requires explicit inventories");
        }
        var typeIds = _closure.Walk(document, _roots.Read(exports));
        _handles.Validate(document, typeIds);
        return _definitions.Define(document, typeIds);
    }
}
