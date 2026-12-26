// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeStructCopierResolver(INativeStructCopierFactory copiers, NativeMarshallingMembers members)
    : INativeStructCopierResolver
{
    private readonly INativeStructCopierFactory _copiers = copiers ?? throw new ArgumentNullException(nameof(copiers));
    private readonly NativeMarshallingMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public INativeStructCopier Resolve(CliTypeIdentity type, MethodImportAttributes attributes, string method) =>
        _copiers.Create(type, NativeScalarConversions.For(_members, attributes)) ??
        throw NativeInteropRejection.For(method, "A struct passed to native code must lay out natively: no fields of reference types " +
            "other than strings and delegates, no fixed arrays or strings by [MarshalAs], and no auto layout.");
}
