// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// The reference fields a stub's struct converts: a string, as a pointer to a native copy, and a delegate, as a function pointer.
internal sealed class NativeStubReferenceFieldPlanner : INativeFieldPlanner
{
    private readonly INativeFieldPlanner _strings;
    private readonly INativeFieldPlanner _delegates;

    public NativeStubReferenceFieldPlanner(INativeFieldPlanner strings, INativeFieldPlanner delegates)
    {
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    }

    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(field);
        return (NativeStringMarshalling.IsString(field.Type) ? _strings : _delegates).Plan(field, pass, types);
    }
}
