// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The names and values of an enum are in a table, and code has its address or what it holds. An enum that gets or loses a member has another
// table, so the code is compiled again.
internal sealed class ChangedEnumMethodFinder(IRunningMethodFinder edited, IChangedEnumReader enums, IRemovedTypeFinderFactory removed, IHeldCodeReader held) : IRunningMethodFinder
{
    private readonly IRunningMethodFinder _edited = edited ?? throw new ArgumentNullException(nameof(edited));
    private readonly IChangedEnumReader _enums = enums ?? throw new ArgumentNullException(nameof(enums));
    private readonly IRemovedTypeFinderFactory _removed = removed ?? throw new ArgumentNullException(nameof(removed));
    private readonly IHeldCodeReader _held = held ?? throw new ArgumentNullException(nameof(held));

    public CutoffFinding<WrittenMethod[]> Find(IReadOnlyCollection<EntityKey> edited, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        if (!_edited.Find(edited, kept, request, metadata).Holds(out var found, out var absent)) return CutoffFinding<WrittenMethod[]>.Blocked(absent);
        var changed = _enums.Read(request, metadata);
        if (changed.Count == 0) return found;
        var reading = kept.Plans.Program.TypeCases.Concat(kept.Facts.PatchLedger?.TypeCases ?? []).Where(cases => cases.Reason == UnitTypeCaseReason.EnumTables ||
            cases.Reason == UnitTypeCaseReason.NamedEnumText && changed.Contains(cases.Enum!.Value));
        return _held.Read(reading, _removed.Create(request), request.Metadata, metadata).Holds(out var methods, out var unread)
            ? found.Concat(methods).DistinctBy(static method => method.Key).ToArray()
            : CutoffFinding<WrittenMethod[]>.Blocked(unread);
    }
}
