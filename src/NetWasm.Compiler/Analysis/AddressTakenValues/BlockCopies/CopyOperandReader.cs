// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class CopyOperandReader(ICopyAddressResolver addresses, ICopyLengthResolver lengths) : ICopyOperandReader
{
    private readonly ICopyAddressResolver _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly ICopyLengthResolver _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));

    public CopyOperands? Read(CopyScan scan, int consumer, int stackLength)
    {
        var chain = new List<int>();
        if (_addresses.Resolve(scan, consumer, stackLength - 3, chain) is not { } destination ||
            _addresses.Resolve(scan, consumer, stackLength - 2, chain) is not { } source ||
            _lengths.Resolve(scan, consumer, stackLength - 1, chain) is not { } length)
        {
            return null;
        }
        return new CopyOperands(destination, source, length, chain);
    }
}
