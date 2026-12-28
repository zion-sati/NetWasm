// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Layout;

// What the bytes of a type table do not say themselves.
internal sealed record RuntimeTypeTableForm(int ReferenceSize, int? SectionMultiple, bool IncludeTypeAttributes, bool IncludeInterfaces)
{
    // Where each section of a program's table starts that edits may add types to.
    public const int EditedSectionMultiple = 4096;
}
