// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Tells where the parts start that a group's nested groups divide its protected code into.
internal interface IProtectedPartStartReader
{
    int[] Read(NestedFlowGroup group);
}
