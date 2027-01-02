// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The array types that a build which takes edits lacks come with the edit (AddedTypeReader). A full compile makes those of any other.
internal sealed class CreatedArrayObstacleFinder(ICreatedArrayReader arrays) : ICreatedArrayObstacleFinder
{
    private readonly ICreatedArrayReader _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public string? Find(EditedMethods analyzed, UnitProgramFacts program, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(program);
        return _arrays.Read(analyzed.Methods.SelectMany(static method => method.Instructions.RuntimeTypes), request, metadata).Except(program.RuntimeTypes).FirstOrDefault() is { } array
            ? $"Array.CreateInstance can make {array}, which the program does not have"
            : null;
    }
}
