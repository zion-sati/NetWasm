// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.ProofVerification;

// Each proof rules out the exception of the check it removed, and only for an instruction of the method it describes.
public sealed class RuledOutExceptionReaderTests
{
    private static readonly CliTypeIdentity Element = CliTypeIdentity.Primitive("int32", CliValueKind.I4, isValueType: true);
    private readonly RuledOutExceptionReader _reader = new();

    [Fact]
    public void AnInstructionWithoutAProofRulesOutNothing() =>
        Assert.Equal(RuledOutExceptions.None, _reader.Read(CreateInstructionRequest(CilOperation.LoadArrayElement)));

    [Theory]
    [InlineData(true, false, (int)(RuledOutExceptions.NullReference | RuledOutExceptions.IndexOutOfRange))]
    [InlineData(false, true, (int)RuledOutExceptions.NullReference)]
    [InlineData(false, false, (int)RuledOutExceptions.None)]
    public void ABoundsProofRulesOutTheNullAndTheIndexException(bool access, bool nonNull, int expected) =>
        Assert.Equal((RuledOutExceptions)expected, _reader.Read(Proven(CreateInstructionRequest(CilOperation.LoadArrayElement),
            proof => proof with { AccessOffsets = access ? [0] : [], NonNullOffsets = nonNull ? [0] : [] })));

    [Theory]
    [InlineData(new[] { 0, 1 }, true)]
    [InlineData(new[] { 0 }, false)]
    [InlineData(new[] { 1 }, false)]
    [InlineData(new int[0], false)]
    public void ARectangularAccessRulesOutTheIndexExceptionOnlyWhenEveryDimensionIsProven(int[] dimensions, bool ruledOut)
    {
        var request = CreateInstructionRequest(CilOperation.LoadRectangularArrayElement,
            operand: new CilOperand.TypeIdentity(CliTypeIdentity.Array(Element, 2)));

        Assert.Equal(ruledOut ? RuledOutExceptions.IndexOutOfRange : RuledOutExceptions.None, _reader.Read(Proven(request,
            proof => proof with { CheckedDimensions = [.. dimensions.Select(static dimension => (0, dimension))] })));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABoundsProofOfAnotherMethodOrInstructionRulesOutNothing(bool otherInstruction)
    {
        var request = Proven(CreateInstructionRequest(CilOperation.LoadArrayElement), static proof => proof with { AccessOffsets = [0] });
        request = otherInstruction
            ? request with { Instruction = I(0, CilOperation.LoadArrayElement) with { OriginalOffset = 9 } }
            : request with { Header = request.Header with { Instructions = [I(0, CilOperation.Nop)] } };

        Assert.Equal(RuledOutExceptions.None, _reader.Read(request));
    }

    [Theory]
    [InlineData(true, false, (int)RuledOutExceptions.DivideByZero)]
    [InlineData(false, true, (int)RuledOutExceptions.Overflow)]
    [InlineData(true, true, (int)(RuledOutExceptions.DivideByZero | RuledOutExceptions.Overflow))]
    public void AnIntegerProofRulesOutTheZeroDivisorAndTheOverflow(bool nonZero, bool nonOverflowing, int expected) =>
        Assert.Equal((RuledOutExceptions)expected, _reader.Read(
            CreateInstructionRequest(CilOperation.Divide, nonZero: nonZero, nonOverflowing: nonOverflowing)));

    [Theory]
    [InlineData(0, true)]
    [InlineData(4, false)]
    public void AnExactStoreRulesOutTheArrayTypeMismatch(int offset, bool ruledOut)
    {
        var request = CreateInstructionRequest(CilOperation.StoreArrayElement);
        request = request with { Context = request.Context with { ExactArrayStores = [offset] } };

        Assert.Equal(ruledOut ? RuledOutExceptions.ArrayTypeMismatch : RuledOutExceptions.None, _reader.Read(request));
    }

    // A proof that learns to record something new fails here until the checked mode verifies it or it joins the second list.
    [Fact]
    public void EveryFactAProofRecordsIsVerifiedOrNamedHere()
    {
        string[] verified =
        [
            "ArrayBoundsProof.AccessOffsets", "ArrayBoundsProof.CheckedDimensions", "ArrayBoundsProof.NonNullOffsets",
            "ArrayStoreProof.ExactStores", "IntegerCheckProof.NonOverflowing", "IntegerCheckProof.NonZeroDivisors",
        ];
        string[] unverified =
        [
            // Where an index comes from, not that a check passes: a wrong one makes a wrong address, which the checked
            // accesses see.
            "ArrayBoundsProof.IndexOffsets",
            // A static read before its initializer ran holds its zero value: a wrong result, and no access goes astray.
            "ArrayBoundsProof.InitializedOffsets",
        ];

        var recorded = typeof(ArrayBoundsProof).Assembly.GetTypes()
            .Where(static type => type.Name.EndsWith("Proof", StringComparison.Ordinal))
            .SelectMany(static type => type.GetProperties()
                .Where(static property => property.PropertyType.IsGenericType &&
                    property.PropertyType.GetGenericTypeDefinition() != typeof(ImmutableArray<>))
                .Select(property => $"{type.Name}.{property.Name}"));

        Assert.Equal(verified.Concat(unverified).Order(StringComparer.Ordinal), recorded.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void NeedsItsRequest() => Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));

    internal static InstructionEmissionRequest Proven(InstructionEmissionRequest request, Func<ArrayBoundsProof, ArrayBoundsProof> prove)
    {
        var header = request.Header with { Instructions = [request.Instruction] };
        return request with
        {
            Header = header with { ArrayBoundsProof = prove(new(header.Instructions, header.Locals, header.LocalSignatureTypes, [])) },
        };
    }
}
