// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedStringPlanner(IAddedStringPlacer placer) : IEditedStringPlanner
{
    private readonly IAddedStringPlacer _placer = placer ?? throw new ArgumentNullException(nameof(placer));

    public CutoffFinding<EditedStrings> Plan(EditedMethods analyzed, PatchLedger ledger, UnitAnswers last, WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        return _placer.Place(analyzed.Methods.SelectMany(static method => method.Instructions.Strings), ledger, last, target);
    }
}
