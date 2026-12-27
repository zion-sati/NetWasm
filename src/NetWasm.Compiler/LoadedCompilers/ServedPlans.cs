// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The plans that one compile was made with, over its own definitions. None before it read any.</summary>
internal sealed class ServedPlans
{
    public UnitPlans? Plans { get; set; }

    // The held ones where the plans are, and others where a definition may have changed.
    public TypeRelationshipKeyCache Keys { get; set; } = new();
}
