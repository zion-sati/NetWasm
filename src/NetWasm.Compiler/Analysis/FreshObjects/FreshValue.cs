// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

// A value a body pushes that can be pushed again later: an integer or null constant, what a local or argument holds now,
// or a fresh object, named by the offset of the newobj that made it. No floating constant is one: 0.0 equals -0.0, and
// two paths that store one each would seem to agree.
internal abstract record FreshValue
{
    internal sealed record Constant(CilOperation Operation, CilOperand Operand) : FreshValue;

    internal sealed record Copy(Slot Slot) : FreshValue;

    internal sealed record Object(int Site) : FreshValue;
}
