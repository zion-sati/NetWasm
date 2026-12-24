// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Plans one type of a pass, the outer one or one its fields hold; null when it has no native layout.
internal interface INativeStructTypePlanner
{
    NativeStructLayout? Plan(CliTypeIdentity type, NativeStructPass pass);
}
