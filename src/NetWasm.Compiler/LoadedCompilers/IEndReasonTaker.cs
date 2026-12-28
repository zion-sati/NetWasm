// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IEndReasonTaker
{
    // Null if none was left, or somebody else has told it.
    EndReason? Take(string notePath);
}
