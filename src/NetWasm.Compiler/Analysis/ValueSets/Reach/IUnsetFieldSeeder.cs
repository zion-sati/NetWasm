// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IUnsetFieldSeeder
{
    // Gives each field no store reached its default, and says whether there was one. The flow has settled.
    bool Seed();
}
