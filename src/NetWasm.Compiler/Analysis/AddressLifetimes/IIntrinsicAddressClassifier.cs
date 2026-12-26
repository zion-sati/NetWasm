// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IIntrinsicAddressClassifier
{
    // Whether a method the compiler answers for itself leaves an address it is given only in its result, as an address.
    bool GivesBack(MethodInstanceModel intrinsic);
}
