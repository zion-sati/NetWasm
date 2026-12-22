// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.Types;

public interface IEntryStaticAccessReader
{
    // The static field addresses a body takes and discards before anything else, in order: each checks its type's
    // initialization on entry.
    ImmutableArray<CilInstruction> Read(ImmutableArray<CilInstruction> body);
}
