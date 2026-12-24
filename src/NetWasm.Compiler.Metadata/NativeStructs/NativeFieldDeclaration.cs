// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A field to plan: its type without custom modifiers, and whether its structure's CharSet is Unicode.
internal sealed record NativeFieldDeclaration(FieldDefinitionModel Field, bool Unicode)
{
    public CliTypeIdentity Type { get; } = Field.SignatureType.Unmodified();

    // The field at offset 0 with its native size and alignment; the structure's planner moves it to its own offset.
    public PlannedNativeField Planned(int size, int alignment, NativeReference? reference = null) =>
        new(new(Field, Type, 0, size, null, null) { Reference = reference }, alignment);
}
