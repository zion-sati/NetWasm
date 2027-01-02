// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.LocalValues;

// What a local holds at one place: the value Class names there, plus Offset, wrapping at 32 bits. Two locals of one class
// differ by their offsets; what the class's value is, nothing says, but for Constant's, which is zero.
internal readonly record struct HeldValue(int Class, int Offset)
{
    internal const int Constant = -1;
}
