// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The struct's own string fields and those of the structs in it.
internal sealed class NativeStructStringFreer(NativeStructLayout narrow, NativeStructLayout wide, NativeMarshallingMembers members) : INativeStructStringFreer
{
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

    public ImmutableArray<CilBodyElement> Free(CilBodyLocal buffer) => Offsets(narrow, 0).Any()
        ? NativeStructLayoutChoice.ByPointerSize(narrow, wide, layout => Offsets(layout, 0).SelectMany(offset => FreeAt(buffer, offset)))
        : [];

    private CilBodyElement[] FreeAt(CilBodyLocal buffer, int offset) =>
    [
        Load(buffer), Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(offset)), Op(CilOperation.ConvertNativeInt), Op(CilOperation.Add),
        Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Pointer)), Call(members.FreeNative),
    ];

    private static IEnumerable<int> Offsets(NativeStructLayout layout, int start) => layout.Fields.SelectMany(field =>
        field.Reference is { Kind: NativeReferenceKind.Utf8Pointer or NativeReferenceKind.Utf16Pointer } ? [start + field.Offset]
        : field.Nested is { } nested ? Offsets(nested, start + field.Offset) : []);
}
