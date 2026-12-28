// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedDelegateTargetReader : IEditedDelegateTargetReader
{
    public ImmutableArray<UnitMethodInstance> Read(EditedMethods analyzed, PatchLedger ledger, UnitProgramFacts program)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(program);
        var named = analyzed.Methods.SelectMany(static method => method.Instructions.CallableMethods).ToArray();
        if (named.Length == 0) return ledger.DelegateTargets;
        var known = program.CallableMethods.Concat(ledger.DelegateTargets).Select(Name).ToHashSet(StringComparer.Ordinal);
        return ledger.DelegateTargets.AddRange(named.Select(UnitMethodInstanceCodec.Encode).Where(method => known.Add(Name(method))));
    }

    // An instance's encoding names all it is made of.
    private static string Name(UnitMethodInstance method) => $"{method.Definition}:{Convert.ToHexString(method.Encoding)}";
}
