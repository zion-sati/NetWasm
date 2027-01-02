// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>How an nwc that compiles an edit ends, for whoever asked it.</summary>
internal static class EditExitCodes
{
    // The edit does not count. Unless whoever asked did not want it, a build has to make it.
    public const int NotKept = 3;
}
