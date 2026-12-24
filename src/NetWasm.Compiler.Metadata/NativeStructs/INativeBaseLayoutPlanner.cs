// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Plans the fields a type inherits, an empty layout when it inherits none; null when its base has no native layout.
internal interface INativeBaseLayoutPlanner
{
    NativeStructLayout? Plan(CliTypeIdentity type, NativeStructPass pass, INativeStructTypePlanner types);
}
