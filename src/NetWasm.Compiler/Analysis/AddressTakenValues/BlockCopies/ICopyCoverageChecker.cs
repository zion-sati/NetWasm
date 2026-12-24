// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface ICopyCoverageChecker
{
    // Whether the length is the whole of a value of the type.
    bool Check(CopyLength length, CliTypeIdentity type);
}
