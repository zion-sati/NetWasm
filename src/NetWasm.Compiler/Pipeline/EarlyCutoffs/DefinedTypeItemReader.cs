// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The types that code builds others from and that are built from none themselves, such as an array's element. A full compile takes
/// nothing from them (ReachabilitySession.AddConstructedType): the array is an item of its own, and so is what the code does with an element.
/// </summary>
internal sealed class DefinedTypeItemReader(IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        return analysis.Instructions.ConstructedTypes.Where(static type => type.Shape is CliTypeShape.Named or CliTypeShape.Primitive)
            .Select(type => _hasher.Hash(ProgramItemKinds.ConstructedTypes, type.CanonicalName));
    }
}
