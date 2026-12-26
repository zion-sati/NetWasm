// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// A method an edit gave a function of its own, and the function's index; for an instantiation, also the instance
/// (UnitMethodInstanceCodec), for an edit of its definition to write it again.
/// </summary>
internal sealed record AppendedFunction(CompiledMethodKey Method, int Index, byte[]? Instance = null);
