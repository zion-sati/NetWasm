// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class CopyAddressResolver(IUnsafeViewClassifier views, ITemporaryResolver temporaries) : ICopyAddressResolver
{
    private readonly IUnsafeViewClassifier _views = views ?? throw new ArgumentNullException(nameof(views));
    private readonly ITemporaryResolver _temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));

    public int? Resolve(CopyScan scan, int consumer, int slot, List<int> chain)
    {
        if (scan.Producers.Find(consumer, slot) is not { } index) return null;
        while (true)
        {
            switch (scan.Instructions[index])
            {
                case { Operation: CilOperation.ConvertNativeUInt or CilOperation.ConvertNativeInt }:
                    chain.Add(index);
                    if (scan.Producers.FindTop(index) is not { } converted) return null;
                    index = converted;
                    continue;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }:
                    chain.Add(index);
                    return local;
                case { Operation: CilOperation.Call } when _views.IsView(scan.Instructions[index]):
                    chain.Add(index);
                    if (scan.Producers.FindTop(index) is not { } viewed) return null;
                    index = viewed;
                    continue;
                case { Operation: CilOperation.LoadLocal } when _temporaries.Resolve(index, scan, chain) is { } stored:
                    index = stored;
                    continue;
                default:
                    return null;
            }
        }
    }
}
