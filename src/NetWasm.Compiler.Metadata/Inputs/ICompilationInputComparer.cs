// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>Finds how a compile's inputs differ from the last compile's.</summary>
public interface ICompilationInputComparer
{
    CompilationInputChanges Compare(CompilationInputs previous, CompilationInputs current);
}
