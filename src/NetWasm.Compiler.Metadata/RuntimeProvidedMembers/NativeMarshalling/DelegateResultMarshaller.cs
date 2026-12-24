// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// A delegate result: a delegate that calls the native function whose pointer was returned, or the delegate a pointer was made for.
internal static class DelegateResultMarshaller
{
    public static NativeResultStreams Plan(CliTypeIdentity type, NativeMarshallingMembers members)
    {
        var native = new CilBodyLocal(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
        var result = new CilBodyLocal(type);
        return new([native, result], [],
            [Store(native), .. NativeDelegateConversions.ToManaged(type, [Load(native)], result, members)], [Load(result)]);
    }
}
