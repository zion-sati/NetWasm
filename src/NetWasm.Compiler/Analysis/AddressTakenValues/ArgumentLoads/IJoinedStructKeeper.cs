// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface IJoinedStructKeeper
{
    // The body with each struct that several ways leave on the stack where they meet in a local of its own from there on; the same body without one.
    CilMethodBody Keep(AddressedBody body);
}
