// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IEntryTestPlanner
{
    // The tests of the program's repeated entries; null when they call the runtime each time.
    EntryTests? Plan(RuntimeInitializationPlan initialization);
}
