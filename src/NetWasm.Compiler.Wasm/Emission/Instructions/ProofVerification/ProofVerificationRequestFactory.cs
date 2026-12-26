// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification;

// A module that verifies its proofs has a throw function for each set of exceptions proofs can rule out. An
// instruction with a proof is then emitted as if it had none, so its emitter writes the ordinary checks, and they throw
// through its set's function, which traps on an exception of the set: a handler could catch the exception itself and
// hide the wrong proof. Any other module emits the instruction as it is.
// The proofs stay in the header for what is no exception check: a type's initialization, and a rectangular access's
// proven dimensions when others are not, whose checks would throw the exception the others can.
internal sealed class ProofVerificationRequestFactory(IRuledOutExceptionReader ruledOut) : IProofVerificationRequestFactory
{
    private readonly IRuledOutExceptionReader _ruledOut = ruledOut ?? throw new ArgumentNullException(nameof(ruledOut));

    // One header of each kind for a method: what an emitter keeps for a method it keys by the header.
    private readonly ConditionalWeakTable<StructuredMethodHeader, StructuredMethodHeader> _unproven = new();
    private readonly ConditionalWeakTable<StructuredMethodHeader, StructuredMethodHeader> _provenDimensionsOnly = new();

    public InstructionEmissionRequest Create(InstructionEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var functions = request.Target.FunctionIndices;
        if (!functions.FirstRuledOutThrow.IsPresent) return request;
        var ruledOut = _ruledOut.Read(request);
        if (ruledOut == RuledOutExceptions.None) return request;
        return request with
        {
            Header = ruledOut.HasFlag(RuledOutExceptions.IndexOutOfRange)
                ? _unproven.GetValue(request.Header, static header => WithoutProofs(header, keepDimensions: false))
                : _provenDimensionsOnly.GetValue(request.Header, static header => WithoutProofs(header, keepDimensions: true)),
            Context = request.Context with
            {
                ManagedThrowFunction = functions.GetRuledOutThrow(ruledOut),
                ExactArrayStores = [],
            },
        };
    }

    private static StructuredMethodHeader WithoutProofs(StructuredMethodHeader header, bool keepDimensions)
    {
        var bounds = header.ArrayBoundsProof;
        return header with
        {
            ArrayBoundsProof = bounds is null ? null : bounds with
            {
                AccessOffsets = [],
                IndexOffsets = [],
                NonNullOffsets = [],
                CheckedDimensions = keepDimensions ? bounds.CheckedDimensions : [],
            },
            IntegerCheckProof = null,
        };
    }
}
