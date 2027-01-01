// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <summary>What a program whose edits added types registers as it starts, after its own.</summary>
/// <param name="Objects">Where the Type objects of those types lie.</param>
/// <param name="SharedArrays">The table of what shared arrays convert to, with the types of the edits; null where they added none to it.</param>
internal sealed record AddedTypeRegistrations(ImmutableArray<TypeObjectRun> Objects, SharedArrayTargetTable? SharedArrays);
