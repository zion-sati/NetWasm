// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The compiler answers a lookup of a member by its name, and the answer stays in the code that asked. A member that the edit adds, takes
// away or brings back may change it. The plans and the ledger name every member that was looked up, found or not, wherever the code that
// asked had the name from.
internal sealed class LookedUpMemberObstacleFinder(IChangedMemberReader changed) : ILookedUpMemberObstacleFinder
{
    private readonly IChangedMemberReader _changed = changed ?? throw new ArgumentNullException(nameof(changed));

    public string? Find(EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        var asked = kept.Plans.Program.AskedMembers.Concat(kept.Facts.PatchLedger?.AskedMembers ?? []).ToHashSet();
        if (asked.Count == 0) return null;
        return _changed.Read(request, metadata).FirstOrDefault(member => asked.Contains(member.Member) || asked.Contains(member.Member with { Name = null })) is { } found
            ? $"{found.Change}, and the app {Asks(found.Member.Kind, byName: asked.Contains(found.Member))}"
            : null;
    }

    private static string Asks(MemberLookupKind kind, bool byName) => kind switch
    {
        MemberLookupKind.Annotations => "asks a type for them",
        MemberLookupKind.ExtensionMark => "asks for the attribute that says so",
        _ when !byName => "looks for every member of that kind",
        MemberLookupKind.Type => "looks for a type by that name",
        _ => "looks for a member by that name",
    };
}
