// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

[Flags]
internal enum ZoneTraits
{
    // The zone or one around it is of the kind.
    Filter = 1,
    Catch = 2,
    FinallyOrFault = 4,
    // The zone and every zone around it are tries.
    OnlyTries = 8,
}
