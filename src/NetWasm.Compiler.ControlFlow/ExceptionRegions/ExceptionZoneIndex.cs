// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// What the transfer checks ask about the zones around an offset (an instruction's, or a branch target's, which need
// not start an instruction).
internal abstract class ExceptionZoneIndex
{
    internal abstract bool InAny(int offset);

    internal abstract bool InFilter(int offset);

    internal abstract bool InFinallyOrFault(int offset);

    internal abstract bool InCatch(int offset);

    // Every zone around the offset, which is inside one, is a try.
    internal abstract bool OnlyInTries(int offset);

    // The same zones are around both offsets.
    internal abstract bool Same(int left, int right);

    // A filter, finally or fault zone around the source is not around the target.
    internal abstract bool LeavesFilterFinallyOrFault(int source, int target);

    // A zone around the target is not around the source.
    internal abstract bool Enters(int source, int target);
}
