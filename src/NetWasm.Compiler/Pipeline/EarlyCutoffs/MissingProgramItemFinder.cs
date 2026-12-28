// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The program is the union of what its methods add, so an edited method that adds only what the last full compile's
/// program holds changes nothing outside itself, whichever method added it then. An analysis carries its items only in a
/// hot-reload build (IMethodItemFingerprinter), so no other build is held to this.
/// </summary>
internal sealed class MissingProgramItemFinder(
    IMethodContributionItemReaderFactory items,
    IProgramItemHasher hasher,
    IEnumerable<IHeldItemReader> held) : IMissingProgramItemFinder
{
    private readonly IMethodContributionItemReaderFactory _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
    private readonly IHeldItemReader[] _held = [.. held ?? throw new ArgumentNullException(nameof(held))];

    public string? Find(EditedMethods edited, IReadOnlySet<InputFingerprint> items, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        foreach (var method in edited.Methods)
        {
            if (method.Items.All(items.Contains)) continue;
            var held = _held.SelectMany(reader => reader.Read(method, edited.Sites, program, metadata)).ToHashSet();
            string? missing = null;
            _items.Create(metadata.Types, metadata.Fields).Read(method, (kind, added) => missing ??= added.FirstOrDefault(name =>
                _hasher.Hash(kind, name) is var item && !items.Contains(item) && !held.Contains(item)));
            if (missing is not null) return $"{method.Method.CanonicalName} adds {missing}, which the program does not have";
        }
        return null;
    }
}
