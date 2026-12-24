// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A string as a pointer to a native copy, or inline in SizeConst characters (ByValTStr).
internal sealed class NativeStringFieldPlanner : INativeFieldPlanner
{
    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(pass);
        switch (field.Field.MarshalAs)
        {
            case null:
                return Pointer(field.Unicode ? NativeReferenceKind.Utf16Pointer : NativeReferenceKind.Utf8Pointer);
            case UnmanagedType.LPStr or UnmanagedType.LPUTF8Str:
                return Pointer(NativeReferenceKind.Utf8Pointer);
            case UnmanagedType.LPWStr or UnmanagedType.LPTStr:
                return Pointer(NativeReferenceKind.Utf16Pointer);
            case UnmanagedType.ByValTStr when field.Field.MarshalAsSizeConst is > 0 and var count:
                var width = field.Unicode ? 2 : 1;
                return field.Planned(count * width, width,
                    new(field.Unicode ? NativeReferenceKind.Utf16Inline : NativeReferenceKind.Utf8Inline, count));
            default:
                return null;
        }

        PlannedNativeField Pointer(NativeReferenceKind kind) => field.Planned(pass.PointerSize, pass.PointerSize, new(kind));
    }
}
