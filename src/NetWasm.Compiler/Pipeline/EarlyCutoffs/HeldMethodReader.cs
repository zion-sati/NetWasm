// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Its declaration says whether the edited program still has it.
internal sealed class HeldMethodReader(IHeldDeclarationReader declarations) : IHeldMethodReader
{
    private readonly IHeldDeclarationReader _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));

    public CutoffFinding<MethodInstanceModel> Read(UnitMethodInstance held, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        if (held.Encoding.Length == 0) throw new InvalidOperationException($"'{held.Definition}' has no instantiation to read.");
        var declaration = UnitDeclarationCodec.Decode(held.Encoding);
        return _declarations.Read(declaration, removed, program, metadata).Holds(out _, out var obstacle)
            ? UnitMethodInstanceCodec.Decode(held, metadata.Methods, metadata.Fields)
            : CutoffFinding<MethodInstanceModel>.Blocked(obstacle);
    }
}
