// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IUsedInstructionReader
{
    // The most instructions that were brought in at once.
    int Most { get; }
}
