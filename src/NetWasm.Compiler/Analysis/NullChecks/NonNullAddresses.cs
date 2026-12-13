// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks;

// The instructions whose managed address is never null: the address of a local, argument, static, array element (of
// any rank: the element address checks its array and indices) or field, or of the value a box holds (ldelema, ldflda and
// unbox check their own object or address, so what they add their offset to is not 0). An address offset from one of
// these (Unsafe.Add, AddByteOffset) is not among them: an access throws where the address it computes is 0, which an
// offset can reach.
internal static class NonNullAddresses
{
    public static bool Pushes(CilOperation operation) => operation is CilOperation.LoadLocalAddress or
        CilOperation.LoadArgumentAddress or CilOperation.LoadStaticFieldAddress or CilOperation.LoadArrayElementAddress or
        CilOperation.LoadRectangularArrayElementAddress or CilOperation.LoadFieldAddress or CilOperation.Unbox;
}
