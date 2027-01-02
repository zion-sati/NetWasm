// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// New objects of one class that paths leave on the stack for the instruction where they meet: its index, the class and the
// load each path ends with.
internal sealed record MetObject(int Join, CliTypeIdentity Type, ImmutableArray<int> Loads);
