// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedStaticDataPlanner(IEditedStringPlanner strings, IEditedStaticFieldPlanner fields, IHeldTypeObjectFinder typeObjects) : IEditedStaticDataPlanner
{
    private readonly IEditedStringPlanner _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IEditedStaticFieldPlanner _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IHeldTypeObjectFinder _typeObjects = typeObjects ?? throw new ArgumentNullException(nameof(typeObjects));

    public CutoffFinding<EditedStaticData> Plan(EditedMethods analyzed, PatchLedger? ledger, UnitPlans plans, UnitAnswers last,
        ProgramMetadataServices metadata, WasmTarget target)
    {
        if (ledger is null) return EditedStaticData.None;
        if (!_strings.Plan(analyzed, ledger, last, target).Holds(out var strings, out var full)) return Blocked(full);
        if (!_fields.Plan(analyzed, strings.Ledger, plans, last, metadata).Holds(out var fields, out var unplaced)) return Blocked(unplaced);
        return new EditedStaticData(strings.Layouts, fields.Layouts, [.. strings.Added, .. fields.Added], fields.Ledger)
        {
            ConstantTypes = fields.ConstantTypes,
            TypeObjects = _typeObjects.Find(analyzed, plans.Numbers, last),
        };
    }

    private static CutoffFinding<EditedStaticData> Blocked(string obstacle) => CutoffFinding<EditedStaticData>.Blocked(obstacle);
}
