// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <param name="Functions">The function of each type's Invoke, then in the same order those that call a delegate of several.</param>
/// <param name="CallTypes">The encoded types that their calls name and the module lacks; they follow its own.</param>
internal sealed record AddedDelegateCode(ImmutableArray<WasmFunctionDefinition> Functions, ImmutableArray<byte[]> CallTypes);
