// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IReceiverAddressEscapeDetector
{
    // Whether the struct's method can leave its caller a copy of the address it is called on.
    bool Detect(MethodInstanceModel method);
}
