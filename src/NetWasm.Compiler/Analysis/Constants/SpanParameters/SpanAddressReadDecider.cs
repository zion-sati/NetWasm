// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

// The reads are a Length or IsEmpty property, one field load, or the field loads of a scalarized copy. The constant
// argument reduction answers the length of a span every caller passes at one length at these reads.
internal sealed class SpanAddressReadDecider(ISpanPropertyReadReader properties, ISpanFieldReadReader fields) : ISpanAddressReadDecider
{
    private readonly ISpanPropertyReadReader _properties = properties ?? throw new ArgumentNullException(nameof(properties));
    private readonly ISpanFieldReadReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public bool ReadsOnly(ImmutableArray<CilInstruction> instructions, int position) =>
        _properties.Read(instructions, position) is not null || _fields.Read(instructions, position).OnlyReads;
}
