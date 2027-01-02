// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;

/// <summary>The type ids of the objects an array of the element type holds.</summary>
internal sealed record ArrayStoreRuns(ProgramNumber ElementTypeId, ImmutableArray<TypeRun> Stored);
