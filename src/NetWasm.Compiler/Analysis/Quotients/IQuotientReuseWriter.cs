// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Quotients;

// The body with each reused quotient kept in a local and each of the remainders computed from it.
internal interface IQuotientReuseWriter
{
    CilMethodBody Write(CilMethodBody body, QuotientCandidates candidates, IReadOnlyCollection<int> reused);
}
