// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

/// <summary>
/// The type ids of the objects a type test matches, and those of the shared arrays (SharedArrayShapes), which may match only by
/// the element in their header, for the runtime to check.
/// </summary>
internal sealed record TypeTestRuns(ImmutableArray<TypeRun> Matching, ImmutableArray<ProgramNumber> Shared);

/// <summary>The type ids First through Last.</summary>
internal readonly record struct TypeRun(ProgramNumber First, ProgramNumber Last, bool IsOneType);
