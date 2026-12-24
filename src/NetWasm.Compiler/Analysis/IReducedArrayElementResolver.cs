// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The reduced type an array of the value type converts through, or null for a type that converts only to itself.
internal interface IReducedArrayElementResolver
{
    string? Resolve(CliTypeIdentity type);
}
