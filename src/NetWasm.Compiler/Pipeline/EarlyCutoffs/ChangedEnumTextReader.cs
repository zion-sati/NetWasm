// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A virtual call that may reach an enum's ToString has the enum's table in its place: with other members the enum answers it in another way,
/// as a class does that an edit gives an override.
/// </summary>
internal sealed class ChangedEnumTextReader(IChangedOverrideReader overrides, IChangedEnumReader enums) : IChangedOverrideReader
{
    private readonly IChangedOverrideReader _overrides = overrides ?? throw new ArgumentNullException(nameof(overrides));
    private readonly IChangedEnumReader _enums = enums ?? throw new ArgumentNullException(nameof(enums));

    public CutoffFinding<ChangedOverrides> Read(EditedProgram program, EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        if (!_overrides.Read(program, request, kept, metadata).Holds(out var changed, out var direct)) return CutoffFinding<ChangedOverrides>.Blocked(direct);
        var enums = _enums.Read(request, metadata);
        if (enums.Count == 0) return changed;
        ImmutableArray<CliTypeIdentity> receivers = [.. program.AllocatedTypes.Where(type => type is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
            enums.Contains(metadata.TypeDefinitions.ResolveTypeIdentity(type).Key))];
        return receivers.IsEmpty ? changed : new ChangedOverrides(changed.Names.Append(nameof(ToString)).ToHashSet(StringComparer.Ordinal), [.. changed.Receivers, .. receivers]);
    }
}
