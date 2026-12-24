// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal interface IExceptionZoneBuilder
{
    // An index of the zones, or null where this builder's index cannot answer for them.
    ExceptionZoneIndex? Build(CilMethodBody body, ImmutableArray<ExceptionZone> zones);
}
