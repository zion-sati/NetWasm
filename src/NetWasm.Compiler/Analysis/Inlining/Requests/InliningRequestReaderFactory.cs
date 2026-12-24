// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal sealed class InliningRequestReaderFactory(
    IJoinedLocalAddressesFactory joinedAddresses,
    IReceiverAddressedLocalFinder receiverLocals,
    IReceiverLocalReader receivers,
    ILoopConditionCallDecider loopConditions,
    ILocalAddressArgumentFinder localAddresses) : IInliningRequestReaderFactory
{
    private readonly IJoinedLocalAddressesFactory _joinedAddresses = joinedAddresses ?? throw new ArgumentNullException(nameof(joinedAddresses));
    private readonly IReceiverAddressedLocalFinder _receiverLocals = receiverLocals ?? throw new ArgumentNullException(nameof(receiverLocals));
    private readonly IReceiverLocalReader _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly ILoopConditionCallDecider _loopConditions = loopConditions ?? throw new ArgumentNullException(nameof(loopConditions));
    private readonly ILocalAddressArgumentFinder _localAddresses = localAddresses ?? throw new ArgumentNullException(nameof(localAddresses));

    public IInliningRequestReader Create(InliningCaller caller, bool nested, bool smallOnly, IReadOnlySet<int> planned)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return new InliningRequestReader(
            caller,
            _joinedAddresses.Create(caller.Body, caller.Producers.Stacks),
            _receiverLocals.Find(caller.Producers),
            _receivers,
            _loopConditions,
            _localAddresses,
            nested,
            smallOnly,
            planned);
    }
}
