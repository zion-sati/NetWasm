// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class CopyLengthResolver(ICalledMethodResolver calledMethods, ITemporaryResolver temporaries) : ICopyLengthResolver
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITemporaryResolver _temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));

    public CopyLength? Resolve(CopyScan scan, int consumer, int slot, List<int> chain)
    {
        if (scan.Producers.Find(consumer, slot) is not { } index) return null;
        while (true)
        {
            switch (scan.Instructions[index])
            {
                case { Operation: CilOperation.ConvertNativeUInt or CilOperation.ConvertNativeInt }:
                case { Operation: CilOperation.ConvertNumeric, Operand: CilOperand.NumericConversion { Checked: false } }:
                    chain.Add(index);
                    if (scan.Producers.FindTop(index) is not { } converted) return null;
                    index = converted;
                    continue;
                case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } }:
                    chain.Add(index);
                    return new CopyLength(value, null);
                case { Operation: CilOperation.SizeOf, Operand: CilOperand.TypeIdentity { Value: var sized } }:
                    chain.Add(index);
                    return new CopyLength(null, sized);
                case { Operation: CilOperation.Call } when _calledMethods.Resolve(scan.Instructions[index]) is
                {
                    Definition: { Name: "SizeOf", IsStatic: true },
                    DeclaringType.CoreLibFullName: "System.Runtime.CompilerServices.Unsafe",
                    MethodArguments: [var argument],
                }:
                    chain.Add(index);
                    return new CopyLength(null, argument);
                case { Operation: CilOperation.LoadLocal } when _temporaries.Resolve(index, scan, chain) is { } stored:
                    index = stored;
                    continue;
                default:
                    return null;
            }
        }
    }
}
