// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IAddressEscapeDetector
{
    // Whether the block's instruction at the index may leave an address where it lives on once the method has returned. What
    // a call does with one is its callee's to answer.
    bool Detect(AddressedCode code, int index);
}
