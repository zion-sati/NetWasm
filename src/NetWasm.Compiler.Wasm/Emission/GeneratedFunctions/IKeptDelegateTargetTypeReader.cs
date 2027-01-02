// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <summary>Reads the types of the functions a program's delegates may call that it binds to none of them.</summary>
internal interface IKeptDelegateTargetTypeReader
{
    ImmutableArray<WasmFunctionType> Read(ImmutableArray<MethodInstanceModel> invokes, PatchReserve reserve);
}
