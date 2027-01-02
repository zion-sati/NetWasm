// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

/// <summary>
/// The bodies the compile emits, by canonical name, and the methods they are the bodies of, by definition.
/// </summary>
internal sealed record SettledProgram(
    ImmutableDictionary<string, CilMethodBody> Bodies, ILookup<EntityKey, MethodInstanceModel> Methods);
