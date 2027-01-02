// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

using static ComparedValues;

public sealed class ValueTypeEqualsEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedAddress)]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedReference)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedAddress)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedReference)]
    public void ComparesEveryField(WasmTarget target, CliValueKind receiver)
    {
        Assert.Equal(1, Compare(target, receiver, Sample, Sample));
        Assert.Equal(0, Compare(target, receiver, Sample, Sample with { Byte = 2 }));
        Assert.Equal(0, Compare(target, receiver, Sample, Sample with { Int = 8 }));
        Assert.Equal(0, Compare(target, receiver, Sample, Sample with { Long = 1L << 40 }));
        Assert.Equal(0, Compare(target, receiver, Sample, Sample with { Float = 2 }));
        Assert.Equal(0, Compare(target, receiver, Sample, Sample with { Double = 2 }));
        Assert.Equal(0, Compare(target, receiver, Sample, Sample with { Reference = 704 }));
    }

    // Single.Equals and Double.Equals: a NaN equals any NaN and no number, and the zeros are equal.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ComparesFloatingFieldsAsTheirEqualsDoes(WasmTarget target)
    {
        var receiver = CliValueKind.ManagedAddress;
        var otherSingle = BitConverter.Int32BitsToSingle(0x7fc00001);
        var otherDouble = BitConverter.Int64BitsToDouble(0x7ff8000000000001);

        Assert.Equal(1, Compare(target, receiver, Sample with { Float = float.NaN }, Sample with { Float = otherSingle }));
        Assert.Equal(1, Compare(target, receiver, Sample with { Double = double.NaN }, Sample with { Double = otherDouble }));
        Assert.Equal(1, Compare(target, receiver, Sample with { Float = 0f }, Sample with { Float = -0f }));
        Assert.Equal(1, Compare(target, receiver, Sample with { Double = 0d }, Sample with { Double = -0d }));
        Assert.Equal(0, Compare(target, receiver, Sample with { Float = float.NaN }, Sample));
        Assert.Equal(0, Compare(target, receiver, Sample, Sample with { Double = double.NaN }));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void NullOrAnotherTypeIsNotEqual(WasmTarget target)
    {
        Assert.Equal(0, Compare(target, CliValueKind.ManagedAddress, Sample, Sample, otherAddress: 0));
        Assert.Equal(0, Compare(target, CliValueKind.ManagedAddress, Sample, Sample, otherType: 10));
    }

    // A value without fields equals any value of its type.
    [Fact]
    public void ATypeWithoutFieldsComparesTypesOnly()
    {
        Assert.Equal(1, Compare(WasmTarget.Wasm32, CliValueKind.ManagedAddress, Sample, Sample with { Int = 8 }, fields: []));
        Assert.Equal(0, Compare(WasmTarget.Wasm32, CliValueKind.ManagedAddress, Sample, Sample, otherType: 10, fields: []));
    }

    // The field's own method gets where the field lies in both structs, and its answer ends the comparison.
    [Theory]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedAddress, 1)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedAddress, 0)]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedReference, 0)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedReference, 1)]
    public void AsksAFieldsOwnMethodWithBothFields(WasmTarget target, CliValueKind receiver, int answer)
    {
        var asked = new List<(long, long)>();
        var method = Asking(EmitterTestSupport.ConstructorKey);
        ImmutableArray<ValueTypeEqualityField> fields = [new(0, Struct) { Method = method }, new(8, Struct) { Method = method }];

        var equal = Compare(target, receiver, Sample, Sample, fields: fields, own: run =>
        {
            var right = run.PopI64();
            asked.Add((run.PopI64(), right));
            run.PushI32(answer);
        });

        long left = Receiver + (receiver == CliValueKind.ManagedReference ? Payload(target) : 0);
        long other = Other + Payload(target);
        Assert.Equal(answer, equal);
        Assert.Equal(answer == 1 ? [(left, other), (left + 8, other + 8)] : [(left, other)], asked);
    }

    private static int Compare(WasmTarget target, CliValueKind receiver, ComparedValue left, ComparedValue right,
        int otherAddress = Other, int otherType = BoxedTypeId, ImmutableArray<ValueTypeEqualityField>? fields = null,
        Action<WasmEvaluator>? own = null)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var published = 0;
        var emitter = new ValueTypeEqualsEmitter(layouts, layouts, new FieldSizes(layouts.Target), new CalledMethods(),
            EmitterTestSupport.CreateReferenceComparisons(layouts), new FixedFields(fields ?? Fields),
            new StructFieldMethodCallEmitter(layouts),
            new RecordingRootPublicationEmitter(_ => published++));
        var request = Request(target, [receiver, CliValueKind.ManagedReference]);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        emitter.Emit(request, writer, Struct, receiver);

        Assert.Equal(1, published);
        var run = new WasmEvaluator(writer.ToInstructions())
        {
            Call = (function, run) =>
            {
                if (own is not null)
                {
                    Assert.Equal(CalledMethods.HashFunction, function);
                    own(run);
                    return;
                }
                Assert.Equal(CalledMethods.EqualsFunction, function);
                run.PushI32(run.PopI32() == run.PopI32() ? 1 : 0);
            },
        };
        var boxed = receiver == CliValueKind.ManagedReference;
        if (boxed) run.Write32(Receiver, BoxedTypeId);
        Write(run, Receiver + (boxed ? Payload(target) : 0), left);
        run.Write32(Other, otherType);
        Write(run, Other + Payload(target), right);
        run.SetAddress(request.Local(0, receiver), Receiver);
        run.SetAddress(request.Local(1, CliValueKind.ManagedReference), otherAddress);
        run.Run();
        return run.I32(request.Local(0, CliValueKind.I4));
    }
}
