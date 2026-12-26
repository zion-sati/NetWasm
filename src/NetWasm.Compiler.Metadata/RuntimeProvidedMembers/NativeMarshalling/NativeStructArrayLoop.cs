// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// What a stub does to every element of an array of structs and its native copy; nothing when the copy is null.
internal static class NativeStructArrayLoop
{
    public static ImmutableArray<CilBodyElement> Copy(NativeStructArrayWalk walk, INativeStructCopier copier,
        NativeCopyDirection direction) => ForEach(walk, copier,
    [
        .. walk.LoadArray, Load(walk.Index),
        Op(CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(walk.Element)), Store(walk.Managed),
        .. copier.Copy([Load(walk.Managed)], walk.Cursor, direction),
    ]);

    public static ImmutableArray<CilBodyElement> FreeStrings(NativeStructArrayWalk walk, INativeStructCopier copier) =>
        copier.Strings.Free(walk.Cursor) is { IsEmpty: false } free ? ForEach(walk, copier, free) : [];

    // for (index = 0, cursor = native; index < array.Length; index++, cursor += size) body
    private static ImmutableArray<CilBodyElement> ForEach(NativeStructArrayWalk walk, INativeStructCopier copier,
        ImmutableArray<CilBodyElement> body)
    {
        var next = new CilBodyLabel();
        var test = new CilBodyLabel();
        var done = new CilBodyLabel();
        return
        [
            Load(walk.Native), Branch(CilOperation.BranchIfFalse, done),
            Load(walk.Native), Store(walk.Cursor), Constant(0), Store(walk.Index), Branch(CilOperation.Branch, test),
            Mark(next),
            .. body,
            Load(walk.Cursor), .. copier.LoadSize, Op(CilOperation.Add), Store(walk.Cursor),
            Load(walk.Index), Constant(1), Op(CilOperation.Add), Store(walk.Index),
            Mark(test),
            Load(walk.Index), .. walk.LoadArray, Op(CilOperation.LoadArrayLength), Op(CilOperation.ConvertInt32),
            Branch(CilOperation.BranchIfLessThanSigned, next),
            Mark(done),
        ];
    }

    private static CilBodyElement Constant(int value) => Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));
}
