// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IPassedAddressLifetimeReader
{
    // Whether something may still hold the address the callee takes as the argument once the callee has returned.
    bool Outlives(MethodInstanceModel callee, int argument);
}
