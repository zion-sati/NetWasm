// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Makes the tables of a compilation from those of an earlier one, so that an edit makes them for the assemblies it changed.</summary>
internal sealed class HeldMaterializationFactory(
    IMetadataCompilationMaterializationFactory whole, IMaterializationRenewer renewer, HeldAssemblies last, HeldAssemblies next) : IMetadataCompilationMaterializationFactory
{
    private readonly IMetadataCompilationMaterializationFactory _whole = whole ?? throw new ArgumentNullException(nameof(whole));
    private readonly IMaterializationRenewer _renewer = renewer ?? throw new ArgumentNullException(nameof(renewer));
    private readonly HeldAssemblies _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly HeldAssemblies _next = next ?? throw new ArgumentNullException(nameof(next));
    private readonly ConditionalWeakTable<MetadataCompilationSnapshot, MetadataCompilationMaterialization> _made = new();

    public MetadataCompilationMaterialization Create(MetadataCompilationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return _made.GetValue(snapshot, Make);
    }

    // The one made whole is held, not those made from it: each edit replaces what the edits before it did.
    private MetadataCompilationMaterialization Make(MetadataCompilationSnapshot snapshot)
    {
        if (_last.Whole is { } held && _renewer.Renew(held, snapshot) is { } renewed)
        {
            _next.Whole = held;
            return renewed;
        }
        return _next.Whole = _whole.Create(snapshot);
    }
}
