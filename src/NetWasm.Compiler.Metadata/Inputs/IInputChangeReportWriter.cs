// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>Writes a plain account of what changed: one line per assembly that is not unchanged.</summary>
public interface IInputChangeReportWriter
{
    string Write(CompilationInputChanges changes);
}
