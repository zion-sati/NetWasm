// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.ProofVerification;

// In a module that verifies its proofs, an instruction with a proof is emitted without it and throws through the function
// of the exceptions the proof ruled out; every other request is handed on as it is.
public sealed class ProofVerificationRequestFactoryTests
{
    [Fact]
    public void AModuleThatVerifiesNoProofsEmitsTheRequestAsItIsWithoutReadingItsProofs()
    {
        var reader = new Reader(RuledOutExceptions.NullReference);
        var request = Request();

        Assert.Same(request, new ProofVerificationRequestFactory(reader).Create(request));
        Assert.Equal(0, reader.Reads);
    }

    [Fact]
    public void AnInstructionWithoutAProofIsEmittedAsItIs()
    {
        var request = Verified(Request());

        Assert.Same(request, new ProofVerificationRequestFactory(new Reader(RuledOutExceptions.None)).Create(request));
    }

    [Theory]
    [InlineData((int)RuledOutExceptions.NullReference, true)]
    [InlineData((int)(RuledOutExceptions.NullReference | RuledOutExceptions.IndexOutOfRange), false)]
    [InlineData((int)RuledOutExceptions.ArrayTypeMismatch, true)]
    public void AProvenInstructionLosesItsProofsAndThrowsThroughItsSetsFunction(int ruledOut, bool keepsDimensions)
    {
        var request = Verified(Request());

        var verified = new ProofVerificationRequestFactory(new Reader((RuledOutExceptions)ruledOut)).Create(request);

        Assert.Equal(500 + ruledOut - 1, verified.Context.ManagedThrowFunction.Value);
        Assert.Empty(verified.Context.ExactArrayStores);
        Assert.Null(verified.Header.IntegerCheckProof);
        var proof = Assert.IsType<ArrayBoundsProof>(verified.Header.ArrayBoundsProof);
        Assert.Empty(proof.AccessOffsets);
        Assert.Empty(proof.IndexOffsets);
        Assert.Empty(proof.NonNullOffsets);
        // A type's initialization is no exception check, and an access with an unproven dimension keeps the proven ones.
        Assert.Equal([0], proof.InitializedOffsets);
        Assert.Equal(keepsDimensions ? [(0, 1)] : [], proof.CheckedDimensions);
        // What the request says beside its proofs is unchanged.
        Assert.Same(request.Instruction, verified.Instruction);
        Assert.Same(request.Stack, verified.Stack);
        Assert.Same(request.Target, verified.Target);
        Assert.Equal(request.Header.Instructions, verified.Header.Instructions);
    }

    // What an emitter gathers for a method it keeps by the method's header (SolePredecessorResolver).
    [Fact]
    public void AMethodsInstructionsShareOneHeader()
    {
        var factory = new ProofVerificationRequestFactory(new Reader(RuledOutExceptions.IndexOutOfRange));
        var request = Verified(Request());

        Assert.Same(factory.Create(request).Header, factory.Create(request with { Stack = [] }).Header);
    }

    [Fact]
    public void AMethodWithoutABoundsProofIsGivenNone()
    {
        var request = Verified(CreateInstructionRequest(CilOperation.Divide, nonZero: true));

        var verified = new ProofVerificationRequestFactory(new Reader(RuledOutExceptions.DivideByZero)).Create(request);

        Assert.Null(verified.Header.ArrayBoundsProof);
        Assert.Null(verified.Header.IntegerCheckProof);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ProofVerificationRequestFactory(null!));
        Assert.Throws<ArgumentNullException>(() => new ProofVerificationRequestFactory(new Reader(RuledOutExceptions.None)).Create(null!));
    }

    private static InstructionEmissionRequest Request()
    {
        var request = RuledOutExceptionReaderTests.Proven(CreateInstructionRequest(CilOperation.LoadArrayElement),
            static proof => proof with
            {
                AccessOffsets = [0],
                NonNullOffsets = [0],
                InitializedOffsets = [0],
                CheckedDimensions = [(0, 1)],
                IndexOffsets = proof.IndexOffsets.Add(0, new(0, 1)),
            });
        return request with
        {
            Header = request.Header with { IntegerCheckProof = new(request.Header.Instructions, [0], [0]) },
            Context = request.Context with { ExactArrayStores = [0], ManagedThrowFunction = OptionalFunctionIndex.At(40) },
        };
    }

    private static InstructionEmissionRequest Verified(InstructionEmissionRequest request) => request with
    {
        Target = request.Target with
        {
            FunctionIndices = request.Target.FunctionIndices with { FirstRuledOutThrow = OptionalFunctionIndex.At(500) },
        },
    };

    private sealed class Reader(RuledOutExceptions ruledOut) : IRuledOutExceptionReader
    {
        public int Reads { get; private set; }

        public RuledOutExceptions Read(InstructionEmissionRequest request)
        {
            Reads++;
            return ruledOut;
        }
    }
}
