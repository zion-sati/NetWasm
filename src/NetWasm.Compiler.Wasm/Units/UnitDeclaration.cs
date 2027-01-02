// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// A virtual method as code calls it, for a later compile, whose metadata may lack the definition. A program has one for each
/// shared dispatch function, so unlike a <see cref="UnitMethodInstance"/> it is written with the types and names the plans have already.
/// </summary>
[JsonConverter(typeof(UnitDeclarationJsonConverter))]
internal sealed record UnitDeclaration(EntityKey Definition, CliTypeIdentity DeclaringType, ImmutableArray<CliTypeIdentity> MethodArguments, MethodSignatureModel Signature);
