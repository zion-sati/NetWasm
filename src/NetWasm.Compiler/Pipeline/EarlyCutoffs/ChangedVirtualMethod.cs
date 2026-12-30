// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>A virtual method that an edit gives a class the program has, or takes from it.</summary>
internal readonly record struct ChangedVirtualMethod(EntityKey Owner, string Name);
