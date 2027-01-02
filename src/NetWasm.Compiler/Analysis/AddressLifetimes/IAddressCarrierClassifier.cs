// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IAddressCarrierClassifier
{
    // Whether a value of the type is an address or may hold one: a reference or a ref struct.
    bool Carries(CliTypeIdentity type);
}
