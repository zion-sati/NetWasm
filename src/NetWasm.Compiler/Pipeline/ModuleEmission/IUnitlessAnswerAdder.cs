// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IUnitlessAnswerAdder
{
    // The layouts with the answers that the methods without a unit got.
    UnitKeptLayouts Add(UnitKeptLayouts layouts, IEnumerable<ImmutableArray<UnitDependency>> asked);
}
