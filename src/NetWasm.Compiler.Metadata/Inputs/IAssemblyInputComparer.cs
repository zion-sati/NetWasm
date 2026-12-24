// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>Finds how one input assembly differs from what the last compile read, null when it read none of its name.</summary>
public interface IAssemblyInputComparer
{
    AssemblyInputDelta Compare(AssemblyInputs? previous, AssemblyInputs current);
}
