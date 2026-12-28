// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// For the flows whose reader asks about other constants than an array's length.
internal sealed class UnreadStaticArrayLengths : IStaticArrayLengthReader
{
    public static UnreadStaticArrayLengths Instance { get; } = new();

    public int? Read(EntityKey field) => null;
}
