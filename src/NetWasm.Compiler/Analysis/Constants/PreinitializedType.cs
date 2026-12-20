// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A type whose static constructor only stores constants in its own static fields: the value each of those fields
// starts with, which the static data holds from the start in place of the constructor's run.
internal sealed record PreinitializedType(EntityKey Owner, ImmutableArray<PreinitializedField> Fields);

// A field's starting value and the type its storage holds it as: a primitive, an enum's underlying primitive, or the
// reference type for null or a string literal (StaticFieldConstantLoads.Storage).
internal readonly record struct PreinitializedField(EntityKey Field, CliTypeIdentity Storage, StoredConstant Value);
