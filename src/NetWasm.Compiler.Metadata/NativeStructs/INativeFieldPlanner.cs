// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Plans one kind of field; null, and the pass Rejected where desktop .NET rejects the field, when it has no native form.
internal interface INativeFieldPlanner
{
    PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types);
}
