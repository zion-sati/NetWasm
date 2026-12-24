// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal interface IConstrainedCallSiteReader
{
    // The constrained call whose call is at the index, or null when the instructions there are not one that binds.
    ConstrainedCallSite? Read(CilMethodBody body, int index);
}
