// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The edited methods' by-ref effects, by method name.</summary>
internal sealed record EditedByRefEffects(ImmutableDictionary<string, ManagedByRefMethodEffects> ByMethod);
