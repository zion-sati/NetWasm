// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal interface IExceptionZoneLister
{
    // A method's try, filter and handler ranges.
    ImmutableArray<ExceptionZone> List(CilMethodBody body);
}
