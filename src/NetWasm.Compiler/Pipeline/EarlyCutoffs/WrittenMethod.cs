// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>A method an edit writes the code of: its definition, and its instance when it is an instantiation.</summary>
internal readonly record struct WrittenMethod(EntityKey Definition, MethodInstanceModel? Constructed = null)
{
    public CompiledMethodKey Key => Constructed is null ? new(Definition) : CompiledMethodKey.Of(Constructed);
}
