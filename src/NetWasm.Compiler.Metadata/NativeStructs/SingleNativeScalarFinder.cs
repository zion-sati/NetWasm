// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// As the Wasm C ABI's single-element struct rule finds it: one field at offset 0 that is as large as the struct.
internal sealed class SingleNativeScalarFinder : ISingleNativeScalarFinder
{
    public CliTypeIdentity? Find(NativeStructLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Fields.Length != 1 || layout.Fields[0] is not { Offset: 0 } field || field.Size != layout.Size)
            return null;
        if (field.Conversion is { } form)
            return form.Native;
        if (field.Nested is { } nested)
            return nested.Scalar;
        return field.Type.Shape is CliTypeShape.Primitive or CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer
            ? field.Type
            : null;
    }
}
