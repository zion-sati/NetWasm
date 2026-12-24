// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

// A value a boundary passes, and whether it enters managed code or leaves it.
internal readonly record struct BoundaryValue(CliTypeIdentity Type, bool EntersManaged);
