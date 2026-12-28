// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Why a loaded compiler ended, in one line, and the file that has the rest where there is more.</summary>
internal sealed record EndReason(string Line, string? Details)
{
    // Of one that was ended for it. It may only have had too much to do on a busy machine.
    public const string NoAnswer = "it did not answer in time";
}
