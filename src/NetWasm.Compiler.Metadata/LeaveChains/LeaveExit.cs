// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.LeaveChains;

// The scopes a leave exits, innermost first, and where it goes.
internal sealed record LeaveExit(IReadOnlyList<int> Scopes, int Target);
