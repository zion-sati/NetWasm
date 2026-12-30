// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The types an edit adds in the order of their numbers, with their fields, and the values and the fields of those that the program had no layout of.
internal sealed record AddedTypeLayouts(
    ImmutableArray<AddedType> Types,
    ImmutableArray<(EntityKey Field, FieldLayout Layout)> Fields,
    ImmutableArray<(string Field, FieldLayout Layout)> InstantiatedFields,
    ImmutableArray<ValueLayout> Values);
