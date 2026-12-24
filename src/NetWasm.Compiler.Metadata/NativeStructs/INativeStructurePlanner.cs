// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Plans the structure Marshal's structure members lay out.
internal interface INativeStructurePlanner
{
    NativeStructurePlan Plan(CliTypeIdentity type, int pointerSize);
}
