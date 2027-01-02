// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// An address lives in arguments, locals, the stack and ref structs, never in an object or a static field. A callee's own
// are gone when it returns, so the address is left only in what it returns, in a ref struct it was given a reference to,
// or in a native int or pointer made of it.
internal sealed class CallAddressLifetimeReader(
    IAddressCarrierClassifier carriers,
    ISpreadingAnswerReader<AddressedCallee> escapes) : ICallAddressLifetimeReader
{
    private readonly IAddressCarrierClassifier _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));
    private readonly ISpreadingAnswerReader<AddressedCallee> _escapes = escapes ?? throw new ArgumentNullException(nameof(escapes));

    public bool Outlives(MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(callee);
        var result = callee.Signature.ReturnSignatureType;
        return result.StackKind == CliValueKind.NativeInt || _carriers.Carries(result) || _escapes.Read(new(callee, false));
    }
}
