// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

// Code that reads fields' values from locals, the loads that define those it is the first to read, each behind a test that its
// object is not null, and those locals' types.
internal sealed record FieldLoadReplacement(ImmutableArray<CilInstruction> Code, ImmutableArray<CilInstruction> Loads, ImmutableArray<CliTypeIdentity> Locals);
