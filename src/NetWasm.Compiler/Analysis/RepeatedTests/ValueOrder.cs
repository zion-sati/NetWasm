// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

// How the left of two values may lie to the right one.
[Flags]
internal enum ValueOrder
{
    None = 0,
    Below = 1,
    Same = 2,
    Above = 4,
}
