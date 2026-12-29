// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>An added type that a list of types may have to take.</summary>
/// <param name="Identity">The type.</param>
/// <param name="Definition">Its definition, for an instantiation that of its generic type; an array or a pointer has none.</param>
internal sealed record ListedType(CliTypeIdentity Identity, TypeDefinitionModel? Definition);
