// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IRetypedCarrierFinder
{
    // Whether the method may take the memory of a ref struct, or of a reference, as another type than it has.
    bool Finds(MethodInstanceModel method, CilMethodBody body);
}
