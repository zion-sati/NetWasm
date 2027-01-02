// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// The struct several returned values are in: its constructor, which takes them, and its fields, one a value.
internal sealed record ReturnedValueMembers(CliTypeIdentity Type, MethodInstanceModel Constructor, ImmutableArray<FieldInstanceModel> Items);
