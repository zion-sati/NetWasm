// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

namespace NetWasm.Compiler.Wasm.Tests.Evaluation;

internal readonly record struct ComparedValue(byte Byte, int Int, long Long, float Float, double Double, int Reference);

// A struct with a field of each kind ValueType.Equals and GetHashCode treat differently, and where a test lays it out.
internal static class ComparedValues
{
    public const int Receiver = 1024;
    public const int Other = 2048;
    public const int BoxedTypeId = 9;
    private const int Alignment = 8;

    public static ComparedValue Sample { get; } = new(1, 7, 3, 1.5f, 2.5, 640);

    public static CliTypeIdentity Struct { get; } =
        CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", "Compared", isValueType: true);

    public static ImmutableArray<ValueTypeEqualityField> Fields { get; } =
    [
        new(0, CliTypeIdentity.Primitive("u1", CliValueKind.I4)),
        new(4, CliTypeIdentity.FromStackKind(CliValueKind.I4)),
        new(8, CliTypeIdentity.FromStackKind(CliValueKind.I8)),
        new(16, CliTypeIdentity.FromStackKind(CliValueKind.F4)),
        new(24, CliTypeIdentity.FromStackKind(CliValueKind.F8)),
        new(32, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)),
    ];

    // Where a boxed value starts in its object.
    public static int Payload(WasmTarget target) =>
        WasmTargetLayout.Align(WasmTargetLayout.For(target).ObjectHeaderSize, Alignment);

    // A method that asks a field's own, called by the function the key has.
    public static MethodInstanceModel Asking(EntityKey method) => new(
        new(method, method, "Asks", true, MethodSignatureModel.Create(CliValueKind.I4), 0), Struct, [],
        MethodSignatureModel.Create(CliValueKind.I4));

    public static void Write(WasmEvaluator run, int address, ComparedValue value)
    {
        run.Memory[address] = value.Byte;
        run.Write32(address + 4, value.Int);
        run.Write64(address + 8, value.Long);
        run.Write32(address + 16, BitConverter.SingleToInt32Bits(value.Float));
        run.Write64(address + 24, BitConverter.DoubleToInt64Bits(value.Double));
        run.Write32(address + 32, value.Reference);
    }

    public static RuntimeIntrinsicEmissionRequest Request(WasmTarget target, IEnumerable<CliValueKind> stack) =>
        EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.ArrayElementType, stack) with
        {
            Target = WasmTargetLayout.For(target),
        };

    internal sealed class FixedFields(ImmutableArray<ValueTypeEqualityField> fields) : IValueTypeEqualityFieldPlanner
    {
        public ImmutableArray<ValueTypeEqualityField> Plan(CliTypeIdentity type, StructComparison comparison)
        {
            Assert.Same(Struct, type);
            return fields;
        }
    }

    internal sealed class FieldSizes(WasmTargetLayout target) : IValueLayoutProvider
    {
        public ValueLayout GetValueLayout(CliTypeIdentity type)
        {
            var size = type.CanonicalName switch
            {
                "primitive:u1" => 1,
                "primitive:i4" or "primitive:f4" => 4,
                "primitive:i8" or "primitive:f8" => 8,
                "primitive:object" => target.AddressSize,
                _ => 40,
            };
            return new(type, size, Math.Min(size, Alignment), []);
        }
    }

    internal sealed class CalledMethods : ICoreLibraryMethods
    {
        public const uint EqualsFunction = 30;
        public const uint HashFunction = 31;

        public EntityKey ObjectEqualsByFirst => EmitterTestSupport.EntryKey;
        public EntityKey ObjectGetValueHashCode => EmitterTestSupport.ConstructorKey;
        public EntityKey EnumFormat => throw new NotSupportedException();
    }
}
