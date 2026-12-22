// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal sealed class NarrowingConversionSelector : INarrowingConversionSelector
{
    public CilInstruction? Select(CliTypeIdentity type) => PrimitiveStorageWidths.Of(type ?? throw new ArgumentNullException(nameof(type))) switch
    {
        "u1" => Conversion(8, unsigned: true),
        "i1" => Conversion(8, unsigned: false),
        "u2" => Conversion(16, unsigned: true),
        "i2" => Conversion(16, unsigned: false),
        _ => null,
    };

    private static CilInstruction Conversion(int bits, bool unsigned) =>
        new(0, 1, CilOperation.ConvertNumeric, new CilOperand.NumericConversion(bits, unsigned, false, false, false));
}
