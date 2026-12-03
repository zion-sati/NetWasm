// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IConstantReturnFinder
{
    // The constant every return of the body returns, or null when the returns differ or one is not known.
    KnownConstant? Find(CilMethodBody body);
}
