// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// One struct's CIL for its layouts at the two pointer sizes: once when they place every field alike, and otherwise by sizeof(nint).
internal static class NativeStructLayoutChoice
{
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

    public static ImmutableArray<CilBodyElement> ByPointerSize(NativeStructLayout narrow, NativeStructLayout wide,
        Func<NativeStructLayout, IEnumerable<CilBodyElement>> write)
    {
        if (Same(narrow, wide))
        {
            return [.. write(narrow)];
        }
        var large = new CilBodyLabel();
        var done = new CilBodyLabel();
        return
        [
            Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(NativeInt)),
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(8)),
            Branch(CilOperation.BranchIfEqual, large),
            .. write(narrow),
            Branch(CilOperation.Branch, done),
            Mark(large),
            .. write(wide),
            Mark(done),
        ];
    }

    // They are one struct's, so they hold the same fields, and a field that converts as a nested struct does in both.
    private static bool Same(NativeStructLayout left, NativeStructLayout right) =>
        left.Size == right.Size &&
        left.Fields.Zip(right.Fields).All(pair => pair.First.Offset == pair.Second.Offset &&
            pair.First.Size == pair.Second.Size &&
            (pair.First.Nested is not { } nested || Same(nested, pair.Second.Nested!)));
}
