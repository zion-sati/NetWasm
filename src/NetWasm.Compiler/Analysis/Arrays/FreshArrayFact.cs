// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays;

// A stack value's constant, or the length of the fresh array it is.
internal readonly record struct FreshArrayFact(int? Constant, int? Length)
{
    public static FreshArrayFact Unknown => default;
}
