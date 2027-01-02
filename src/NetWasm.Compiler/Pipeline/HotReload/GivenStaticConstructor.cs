// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// A static constructor that an edit gave a class of the running program, for fields with an initial value, and the static fields
/// the class had before. The app may have stored into those while nothing ran the constructor. An access to a later one runs it.
/// </summary>
internal sealed record GivenStaticConstructor(EntityKey Constructor, ImmutableArray<EntityKey> Fields);
