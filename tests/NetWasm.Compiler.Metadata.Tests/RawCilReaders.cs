// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Tests;

// The raw CIL instruction reader as the compiler composes it.
internal static class RawCilReaders
{
    internal static RawCilInstructionReader Create() => new(new RawCilBranchTargetReader());
}
