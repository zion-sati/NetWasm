// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The struct's own delegate fields and those of the structs in it; both targets' layouts have the same ones.
internal sealed class NativeStructDelegateKeeper(CliTypeIdentity type, NativeStructLayout layout, NativeMarshallingMembers members) : INativeStructDelegateKeeper
{
    public ImmutableArray<CilBodyElement> KeepAlive(ImmutableArray<CilBodyElement> managed) => [.. Kept(layout, type, managed)];

    private IEnumerable<CilBodyElement> Kept(NativeStructLayout fields, CliTypeIdentity owner, ImmutableArray<CilBodyElement> managed)
    {
        foreach (var field in fields.Fields)
        {
            var instance = new CilOperand.FieldInstance(new FieldInstanceModel(field.Field, owner, field.Type));
            IEnumerable<CilBodyElement> kept = field.Reference is { Kind: NativeReferenceKind.Delegate }
                ? [.. managed, Op(CilOperation.LoadField, instance), Call(members.KeepAlive)]
                : field.Nested is { } nested ? Kept(nested, field.Type, managed.Add(Op(CilOperation.LoadFieldAddress, instance))) : [];
            foreach (var element in kept)
            {
                yield return element;
            }
        }
    }
}
