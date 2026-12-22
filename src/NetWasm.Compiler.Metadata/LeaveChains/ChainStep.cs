// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.LeaveChains;

// A leave added at the end of a scope, towards a target.
internal readonly record struct ChainStep(int Scope, int Target);
