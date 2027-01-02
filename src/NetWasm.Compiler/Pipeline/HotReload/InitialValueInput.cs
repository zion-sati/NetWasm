// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>A value an instruction takes from the stack, and the instruction that pushed it, or none where the paths to it differ.</summary>
internal readonly record struct InitialValueInput(int? Producer, CliValueKind Kind);
