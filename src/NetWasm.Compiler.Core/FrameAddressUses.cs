// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// What an instruction does with an address of a local or an argument it takes: reads through it (ldfld, ldobj), drops
// it (pop), writes through it as a store's target or a clear (stfld, stobj, initobj), takes another address of the same
// slot from it (dup copies it, ldflda takes a field's), or lets it escape: anything else, a call or a store of the
// address itself among them, after which code the method does not see may write through it.
public enum FrameAddressUse
{
    Escapes,
    Reads,
    Drops,
    Writes,
    Derives,
}

public interface IFrameAddressUseClassifier
{
    // What the consumer does with the address it takes at `depth` beneath the top of the stack it starts with (1 the
    // top).
    FrameAddressUse Classify(CilInstruction consumer, int depth);
}

// A store takes its target beneath the value it stores: an address it stores escapes.
public sealed class FrameAddressUseClassifier : IFrameAddressUseClassifier
{
    public FrameAddressUse Classify(CilInstruction consumer, int depth)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        return consumer.Operation switch
        {
            CilOperation.Duplicate or CilOperation.LoadFieldAddress => FrameAddressUse.Derives,
            CilOperation.LoadField or CilOperation.LoadObject => FrameAddressUse.Reads,
            CilOperation.Pop => FrameAddressUse.Drops,
            CilOperation.InitializeObject => FrameAddressUse.Writes,
            CilOperation.StoreField or CilOperation.StoreObject when depth == 2 => FrameAddressUse.Writes,
            _ => FrameAddressUse.Escapes,
        };
    }
}
