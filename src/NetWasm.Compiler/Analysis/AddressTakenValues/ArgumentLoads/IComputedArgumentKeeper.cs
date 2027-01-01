// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface IComputedArgumentKeeper
{
    // The body with the arguments that a call computes after a struct it takes in locals of their own, or the same body.
    CilMethodBody Keep(AddressedBody body);
}
