// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class TerminalBranchPlacer(ITerminalBranchPathReader paths, IFramedSideSelector sides,
    ITerminalFramePlanAssembler assembler) : ITerminalBranchPlacer
{
    private readonly ITerminalBranchPathReader _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IFramedSideSelector _sides = sides ?? throw new ArgumentNullException(nameof(sides));
    private readonly ITerminalFramePlanAssembler _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));

    public TerminalBranchValueFramePlan? Place(TerminalFrameFacts facts, int at) =>
        facts.Method.Body.Regions[at] is StructuredIf branch &&
        _paths.Read(facts, branch, at) is { } paths &&
        _sides.Select(facts, paths) is { } side
            ? _assembler.Assemble(branch, paths, side, facts.Layout.SpilledScalarLocals)
            : null;
}
