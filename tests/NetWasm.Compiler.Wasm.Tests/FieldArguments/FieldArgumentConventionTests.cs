// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

// Where a call's argument passed by its fields comes from.
public sealed class FieldArgumentConventionTests
{
    private const int Call = 9;
    private const int Position = 1;
    private const int Temporary = 4;
    private static readonly WasmInstruction Value = Get(30);
    private readonly RecordingInstructionWriter _code = new();
    private readonly Fields _fields = new();

    // The caller's own argument, forwarded whole, comes from the parameters it arrived in.
    [Fact]
    public void AForwardedArgumentComesFromTheCallersParameters()
    {
        Emit(Context() with
        {
            InPlaceFieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(0, PairArgument),
            ForwardedFieldArguments = ImmutableDictionary<(int, int), int>.Empty.Add((Call, Position), 0),
        }, Position);

        Assert.Equal([Get(3), Get(4)], _code.ToInstructions());
    }

    [Fact]
    public void ATemporaryInLanesComesFromThem()
    {
        Emit(InLanes(), Position);

        Assert.Equal([Get(20), Get(21)], _code.ToInstructions());
    }

    // Only the argument planned at the call's position is taken from the lanes; others, and those of a call outside a
    // managed method, are read through the address on the stack.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnyOtherArgumentIsReadThroughItsAddress(bool isInAMethod)
    {
        var scratch = new VectorScratch(1, 2);

        new FieldArgumentConvention(PairShape, _fields).Emit(_code, code => code.Write(Value),
            new(isInAMethod ? InLanes() : null, Call, Position + 1, scratch));

        Assert.Equal([Value], _code.ToInstructions());
        Assert.Equal((PairShape, scratch), Assert.Single(_fields.Read));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var convention = new FieldArgumentConvention(PairShape, _fields);

        Assert.Throws<ArgumentNullException>(() => convention.Emit(_code, null!, new()));
        Assert.Throws<ArgumentNullException>(() => convention.Emit(_code, _ => { }, null!));
        Assert.Throws<ArgumentNullException>(() => new FieldArgumentConvention(null!, _fields));
        Assert.Throws<ArgumentNullException>(() => new FieldArgumentConvention(PairShape, null!));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeArgumentConventionFactory(null!, _fields));
        Assert.Throws<ArgumentNullException>(() => new ValueTypeArgumentConventionFactory(new PairShapes(), null!));
    }

    private void Emit(MethodEmissionContext context, int position) => new FieldArgumentConvention(PairShape, _fields).Emit(_code,
        _ => Assert.Fail("The argument is not on the stack."), new(context, Call, position));

    private static MethodEmissionContext Context() => CreateMethodEmissionContext(4);

    private static MethodEmissionContext InLanes() => Context() with
    {
        ArgumentLanes = ArgumentLanePlan.Empty with { Arguments = ImmutableDictionary<(int, int), int>.Empty.Add((Call, Position), Temporary) },
        ArgumentLaneLocals = ImmutableDictionary<int, ImmutableArray<int>>.Empty.Add(Temporary, [20, 21]),
    };

    private static WasmInstruction Get(int local) =>
        WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local));

    // Pushes the address once and says what was asked.
    private sealed class Fields : IStructResultEmitter
    {
        public List<(StructResultShape, VectorScratch?)> Read { get; } = [];

        public void Emit(IWasmInstructionWriter code, StructResultShape shape, Action<IWasmInstructionWriter> emitAddress,
            VectorScratch? scratch = null)
        {
            Read.Add((shape, scratch));
            emitAddress(code);
        }

        public void Emit(IWasmInstructionWriter code, StructResultShape shape, ImmutableArray<int> locals,
            Action<IWasmInstructionWriter> emitAddress, VectorScratch? scratch = null) => throw new NotSupportedException();
    }
}
