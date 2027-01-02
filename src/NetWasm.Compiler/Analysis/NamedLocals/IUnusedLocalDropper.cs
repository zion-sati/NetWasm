// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NamedLocals;

internal interface IUnusedLocalDropper
{
    // The body without the locals it doesn't name, where it has so many that they keep calls from being inlined.
    CilMethodBody Drop(CilMethodBody body);
}
