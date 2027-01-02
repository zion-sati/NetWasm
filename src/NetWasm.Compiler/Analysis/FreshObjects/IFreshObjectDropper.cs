// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshObjectDropper
{
    // The state once something it does not follow may reach the object the value is, and so every object its fields hold;
    // the same state for any other value.
    FreshObjectState Drop(FreshObjectState state, FreshValue? value);
}
