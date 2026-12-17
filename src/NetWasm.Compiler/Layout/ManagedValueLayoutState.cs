// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// The layouts a compile resolves, only ever added to (AddedLayouts).
internal sealed class ManagedValueLayoutState
{
    public AddedLayouts<EntityKey, FieldLayout> Fields { get; } = new();
    public AddedLayouts<string, FieldLayout> ConstructedFields { get; } = new(StringComparer.Ordinal);
    public AddedLayouts<CliTypeIdentity, ValueLayout> Values { get; } = new();
    public AddedLayoutSet<CliTypeIdentity> CompletedMetadataLayouts { get; } = new();

    public ManagedValueLayoutState() { }

    public ManagedValueLayoutState(ManagedValueLayoutState source)
    {
        ArgumentNullException.ThrowIfNull(source);
        foreach (var pair in source.Fields) Fields.Add(pair.Key, pair.Value);
        foreach (var pair in source.ConstructedFields) ConstructedFields.Add(pair.Key, pair.Value);
        foreach (var pair in source.Values) Values.Add(pair.Key, pair.Value);
        foreach (var type in source.CompletedMetadataLayouts) CompletedMetadataLayouts.Add(type);
    }
}
