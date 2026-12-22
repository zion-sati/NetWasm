// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// Reads the evaluation stack's depth before each instruction of a body, by offset; null for a body it cannot follow.
internal interface ICilStackDepthReader
{
    IReadOnlyDictionary<int, int>? Read(CilMethodBody body);
}
