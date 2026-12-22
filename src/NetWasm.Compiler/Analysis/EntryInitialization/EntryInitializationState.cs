// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// The owners whose check a body's entry has or will have, and the type initializations read for the body so far.
internal sealed class EntryInitializationState(IEnumerable<StaticFieldOwner> checkedOwners)
{
    // The owners' initialization keys.
    public HashSet<(EntityKey Type, CliTypeIdentity? Instantiation)> Checked { get; } =
        [.. checkedOwners.Select(static owner => owner.InitializationKey)];

    public Dictionary<EntityKey, TypeInitialization> Initializations { get; } = [];
}
