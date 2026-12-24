// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays;

// Where a stack value came from: a local plus a constant offset, the local's array length plus an offset, a constant,
// or the sum of two locals, Local and Base, plus an offset, as a span read at `start + index` computes its index. Such
// a sum may also add or subtract a third local, Term, as an image row above is read at `start + index - width`.
internal readonly record struct ValueOrigin(int? Local, int Offset, bool Constant, bool Length = false, int? Base = null,
    int? Term = null, bool TermNegated = false)
{
    public static ValueOrigin Unknown => default;

    public static ValueOrigin FromLocal(int local) => new(local, 0, false);
}
