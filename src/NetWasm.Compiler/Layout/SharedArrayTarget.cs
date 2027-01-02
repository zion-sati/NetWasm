// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <param name="Element">The type that the array's own element must convert to.</param>
/// <param name="Shape">The shape the array must have: 0 for a vector, else its rank.</param>
internal sealed record SharedArrayTarget(CliTypeIdentity Element, int Shape);
