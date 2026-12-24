// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal enum ReceiverOriginKind
{
    Unknown,
    // An object newobj just produced.
    Constructed,
    // The method's argument 0.
    This,
    // A local or argument read before the block that read it stored it.
    Loaded,
}

// Where the value in a stack position came from; for a loaded value, the block that loaded it.
internal readonly record struct ReceiverOrigin(ReceiverOriginKind Kind, Slot Slot, int Block)
{
    public static ReceiverOrigin Unknown => default;
    public static ReceiverOrigin Constructed => new(ReceiverOriginKind.Constructed, default, 0);
    public static ReceiverOrigin This => new(ReceiverOriginKind.This, new Slot(true, 0), 0);
}
