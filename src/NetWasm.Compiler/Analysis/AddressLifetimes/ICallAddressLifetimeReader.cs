// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface ICallAddressLifetimeReader
{
    // Whether an address among the callee's arguments may still be held by something once the callee has returned.
    bool Outlives(MethodInstanceModel callee);
}
