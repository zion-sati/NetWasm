// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

// Something after the ldarga takes the address it pushes, so the method has an instruction there.
internal sealed class SpanPropertyReadReader(ICalledMethodResolver calledMethods) : ISpanPropertyReadReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public string? Read(ImmutableArray<CilInstruction> instructions, int position) =>
        new InstructionSequence(instructions).Next(position) is var call && instructions[call].Operation == CilOperation.Call &&
        _calledMethods.Resolve(instructions[call]) is
        {
            DeclaringType.CanonicalName: CharSpanTypes.ReadOnlyCharSpan or CharSpanTypes.CharSpan,
            Definition.Name: "get_Length" or "get_IsEmpty",
        } read
            ? read.Definition.Name
            : null;
}
