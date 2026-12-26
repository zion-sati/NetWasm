// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A delegate in a stub's struct, as a function pointer. Desktop .NET refuses a generic delegate type.
internal sealed class NativeDelegateFieldPlanner : INativeFieldPlanner
{
    private readonly INativeStructSource _structs;

    public NativeDelegateFieldPlanner(INativeStructSource structs) => _structs = structs ?? throw new ArgumentNullException(nameof(structs));

    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(pass);
        return field.Field.MarshalAs is null or UnmanagedType.FunctionPtr && field.Type is { Shape: CliTypeShape.Named, IsValueType: false } &&
            _structs.Describe(field.Type) is { Definition: { IsDelegate: true, GenericArity: 0 } }
            ? field.Planned(pass.PointerSize, pass.PointerSize, new(NativeReferenceKind.Delegate))
            : null;
    }
}
