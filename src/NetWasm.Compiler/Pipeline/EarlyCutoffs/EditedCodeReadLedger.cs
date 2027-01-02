// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedCodeReadLedger(IUncompiledMethodSelector uncompiled) : IEditedCodeReadLedger
{
    private readonly IUncompiledMethodSelector _uncompiled = uncompiled ?? throw new ArgumentNullException(nameof(uncompiled));

    public PatchLedger Extend(PatchLedger ledger, EarlyCutoffRequest request, EditedMethods analyzed)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(analyzed);
        var read = _uncompiled.Select(request.Metadata.ReadMethods.Methods, request.Options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal),
            analyzed.Methods.Select(static method => method.Method.Definition.Key).ToHashSet());
        return ledger with
        {
            ReadMethods = [.. ledger.ReadMethods.Union(read).OrderBy(static method => method.Assembly.Name, StringComparer.Ordinal).ThenBy(static method => method.MetadataToken)],
        };
    }
}
