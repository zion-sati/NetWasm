// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IStaticArrayLengthReader
{
    // The length of the array a load of this static field reads, or null where it is not known.
    int? Read(EntityKey field);
}
