// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The program is the union of what its methods add, so an edited method that adds only what the last full compile's
/// program holds changes nothing outside itself, whichever method added it then. An analysis carries its items only in a
/// hot-reload build (IMethodItemFingerprinter), so no other build is held to this. A method it calls must also be one the
/// receiver flow followed: calling one that it did not would give the flow all that method does.
/// </summary>
internal sealed class MissingProgramItemFinder(
    IMethodContributionItemReader items,
    IProgramItemHasher hasher) : IMissingProgramItemFinder
{
    private readonly IMethodContributionItemReader _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public string? Find(IEnumerable<ReachableMethodAnalysis> edited, IReadOnlySet<InputFingerprint> program)
    {
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(program);
        foreach (var method in edited)
        {
            var facts = method.Instructions;
            if (facts.Methods.Select(static called => called.Method).Concat(facts.CallableMethods)
                .FirstOrDefault(called => program.Contains(_hasher.Hash(ProgramItemKinds.Unfollowed, called.CanonicalName))) is { } unfollowed)
                return $"{method.Method.CanonicalName} calls {unfollowed.CanonicalName}, which the program's receiver flow did not follow";
            if (method.Items.All(program.Contains)) continue;
            string? missing = null;
            _items.Read(method, (kind, added) =>
                missing ??= added.FirstOrDefault(name => !program.Contains(_hasher.Hash(kind, name))));
            return $"{method.Method.CanonicalName} adds {missing}, which the program does not have";
        }
        return null;
    }
}
