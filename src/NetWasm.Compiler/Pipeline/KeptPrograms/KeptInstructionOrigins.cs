// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>What a kept instruction says of where it came from.</summary>
[Flags]
internal enum KeptInstructionOrigins
{
    None = 0,
    OriginalOffset = 1,
    SequencePoint = 2,
    CallSite = 4,
    Inlined = 8,
    Suspends = 16,
}
