// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

// The reads are the field loads of any struct, also of its scalarized copy, or of a span also a Length or IsEmpty
// property. The constant argument reduction answers the length of a span every caller passes at one length, and
// the fields of a struct every caller passes as default, at these reads.
internal sealed class ParameterAddressReadDecider(ISpanPropertyReadReader properties, IParameterFieldLoadReader loads) : IParameterAddressReadDecider
{
    private readonly ISpanPropertyReadReader _properties = properties ?? throw new ArgumentNullException(nameof(properties));
    private readonly IParameterFieldLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));

    public bool ReadsOnly(ImmutableArray<CilInstruction> instructions, int position) =>
        !_loads.Read(instructions, position).Loads.IsEmpty || _properties.Read(instructions, position) is not null;
}
