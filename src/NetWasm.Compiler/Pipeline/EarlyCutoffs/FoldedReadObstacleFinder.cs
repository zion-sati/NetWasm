// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class FoldedReadObstacleFinder(IFoldedFieldReadFinderFactory foldedReads) : IFoldedReadObstacleFinder
{
    private readonly IFoldedFieldReadFinderFactory _foldedReads = foldedReads ?? throw new ArgumentNullException(nameof(foldedReads));

    // A method analyzed alone keeps its loads of fields a full compile reads as their defaults (a static field nothing
    // writes, an instance field of a class nothing writes in the instantiation the load names): an edited method
    // reading such a field compiles in full. (An edit adding or removing a write changes its contribution.)
    public string? Find(EditedMethods analyzed, UnitFieldWrites? writes, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(metadata);
        if (writes is null) return null;
        var instanceWrites = new InstantiationFieldWrites(
            writes.InstanceEverywhere, writes.InstanceSomeInstantiation, writes.InstanceInstantiations);
        var reads = _foldedReads.Create(metadata.Fields, metadata.Types, metadata.TypeDefinitions);
        foreach (var method in analyzed.Methods)
        {
            if (reads.Find(method.Body.Body.Instructions, writes.Written, instanceWrites) is { } field)
            {
                return $"{method.Method.CanonicalName} reads {metadata.Symbols.Format(field.DeclaringType)}.{field.Name}, " +
                    "which nothing wrote in the last compile, so a full compile folds it";
            }
        }
        return null;
    }
}
