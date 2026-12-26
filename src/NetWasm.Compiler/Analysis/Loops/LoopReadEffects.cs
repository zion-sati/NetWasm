// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

// What a loop's instructions may change before a later read in the loop.
internal sealed class LoopReadEffects
{
    public bool ChangesEveryField { get; set; }
    public HashSet<EntityKey> StoredFields { get; } = [];
    public HashSet<Slot> WrittenSlots { get; } = [];
    // The types whose initializer a static access in the loop may run.
    public HashSet<string> StaticTypes { get; } = [];
    // The fields the loop's stores may change besides those they name, one overwrite for each kind of place and storage.
    public Dictionary<(FieldContainer From, FieldStorage Stored), FieldOverwrite> Overwrites { get; } = [];
    // Whether the loop may change the reference an array element holds (FieldLoadEffect.ChangesReferenceElements).
    public bool ChangesReferenceElements { get; set; }
}
