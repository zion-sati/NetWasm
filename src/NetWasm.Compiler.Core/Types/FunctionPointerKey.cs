// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Types;

/// <summary>
/// A function pointer by its signature's header, counts and types; <paramref name="Types"/> has the return type first,
/// then the parameters', compared by reference.
/// </summary>
public readonly record struct FunctionPointerKey(byte Header, int GenericArity, int RequiredParameterCount, TypeInstantiationKey Types);
