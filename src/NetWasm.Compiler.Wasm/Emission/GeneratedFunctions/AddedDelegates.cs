// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <param name="Invokes">The Invoke method of each delegate type.</param>
/// <param name="Functions">The program's functions, with those of these types.</param>
/// <param name="ModuleTypes">The function types of the program's module as it encodes them.</param>
internal sealed record AddedDelegates(ImmutableArray<MethodInstanceModel> Invokes, FunctionIndexMap Functions, ImmutableArray<ReadOnlyMemory<byte>> ModuleTypes);
