// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.TryReentries;

// A catch's leave back into its own try, to the instruction at Target.
internal readonly record struct TryReentry(ExceptionZone Try, int Target);
