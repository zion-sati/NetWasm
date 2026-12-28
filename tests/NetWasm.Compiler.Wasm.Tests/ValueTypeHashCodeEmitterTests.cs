// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

using static ComparedValues;

public sealed class ValueTypeHashCodeEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedAddress)]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedReference)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedAddress)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedReference)]
    public void CombinesEveryFieldInOrder(WasmTarget target, CliValueKind receiver)
    {
        var value = Sample with { Long = (3L << 32) | 5 };
        var expected = 17;
        foreach (var hash in (int[])[value.Byte, value.Int, 3 ^ 5, BitConverter.SingleToInt32Bits(value.Float),
            Fold(BitConverter.DoubleToInt64Bits(value.Double)), value.Reference + 1])
        {
            expected = unchecked(expected * 31 + hash);
        }

        Assert.Equal(expected, Hash(target, receiver, value));
    }

    // Values that compare equal hash alike: any NaN, and either zero.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EqualFloatingValuesHashAlike(WasmTarget target)
    {
        var receiver = CliValueKind.ManagedAddress;
        var single = Hash(target, receiver, Sample with { Float = float.NaN });
        var wide = Hash(target, receiver, Sample with { Double = double.NaN });

        Assert.Equal(single, Hash(target, receiver, Sample with { Float = BitConverter.Int32BitsToSingle(0x7fc00001) }));
        Assert.Equal(wide, Hash(target, receiver, Sample with { Double = BitConverter.Int64BitsToDouble(0x7ff8000000000001) }));
        Assert.Equal(Hash(target, receiver, Sample with { Float = 0f }), Hash(target, receiver, Sample with { Float = -0f }));
        Assert.Equal(Hash(target, receiver, Sample with { Double = 0d }), Hash(target, receiver, Sample with { Double = -0d }));
        Assert.NotEqual(single, Hash(target, receiver, Sample));
        Assert.NotEqual(wide, Hash(target, receiver, Sample));
    }

    [Fact]
    public void ATypeWithoutFieldsHashesToTheSeed() =>
        Assert.Equal(17, Hash(WasmTarget.Wasm32, CliValueKind.ManagedAddress, Sample, []));

    // The field's own method gets where the field lies, and its hash code counts as a field's own value does.
    [Theory]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedAddress)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedAddress)]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedReference)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedReference)]
    public void AsksAFieldsOwnMethodWithTheField(WasmTarget target, CliValueKind receiver)
    {
        var method = Asking(EmitterTestSupport.EntryKey);
        var asked = new List<long>();

        var hash = Hash(target, receiver, Sample, [Fields[1], new(8, Struct) { Method = method }], run =>
        {
            asked.Add(run.PopI64());
            run.PushI32(5);
        });

        Assert.Equal((17 * 31 + Sample.Int) * 31 + 5, hash);
        Assert.Equal([Receiver + (receiver == CliValueKind.ManagedReference ? Payload(target) : 0) + 8], asked);
    }

    private static int Fold(long bits) => (int)bits ^ (int)(bits >>> 32);

    private static int Hash(WasmTarget target, CliValueKind receiver, ComparedValue value,
        ImmutableArray<ValueTypeEqualityField>? fields = null, Action<WasmEvaluator>? own = null)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var published = 0;
        var emitter = new ValueTypeHashCodeEmitter(layouts, new FieldSizes(layouts.Target), new CalledMethods(),
            new FixedFields(fields ?? Fields), new StructFieldMethodCallEmitter(layouts), new RecordingRootPublicationEmitter(_ => published++));
        var request = Request(target, [receiver]);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        emitter.Emit(request, writer, Struct, receiver);

        Assert.Equal(1, published);
        var run = new WasmEvaluator(writer.ToInstructions())
        {
            Call = (function, run) =>
            {
                if (own is not null)
                {
                    Assert.Equal(CalledMethods.EqualsFunction, function);
                    own(run);
                    return;
                }
                Assert.Equal(CalledMethods.HashFunction, function);
                run.PushI32(run.PopI32() + 1);
            },
        };
        Write(run, Receiver + (receiver == CliValueKind.ManagedReference ? Payload(target) : 0), value);
        run.SetAddress(request.Local(0, receiver), Receiver);
        run.Run();
        return run.I32(request.Local(0, CliValueKind.I4));
    }
}
