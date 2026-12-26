// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>A function to add to a finished module: its type as the type section holds it, and its body.</summary>
public sealed record AppendedModuleFunction(byte[] Type, byte[] Body);
