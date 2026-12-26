// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// Bodies, Vector128 methods and capabilities for the constant vector rules' tests.
internal static class ConstantVectorTestSupport
{
    public const int ShuffleToken = 0x06000001;
    public const int BroadcastToken = 0x06000002;
    public const int ElementsToken = 0x06000003;
    public const int ToScalarToken = 0x06000004;
    public const int AddToken = 0x06000005;
    public const int MultiplyToken = 0x06000006;
    public const int SubtractToken = 0x06000007;
    public const int ReinterpretToken = 0x06000008;
    public const int PackedToken = 0x06000009;

    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity Vectors = CliTypeIdentity.Named(Core, "System.Runtime.Intrinsics", "Vector128", false);
    private static readonly CliTypeIdentity VectorOfT =
        CliTypeIdentity.Named(Core, "System.Runtime.Intrinsics", "Vector128`1", isValueType: true);

    public static CliTypeIdentity Lane(string element) => CliTypeIdentity.Primitive(element, element switch
    {
        "i8" or "u8" => CliValueKind.I8,
        "f4" => CliValueKind.F4,
        "f8" => CliValueKind.F8,
        "nativeint" => CliValueKind.NativeInt,
        _ => CliValueKind.I4,
    });

    public static CliTypeIdentity Vector(CliTypeIdentity lane) => CliTypeIdentity.GenericInstantiation(VectorOfT, [lane]);

    public static MethodInstanceModel Shuffle(CliTypeIdentity lane, int token = ShuffleToken) => Method(token, "Shuffle",
        MethodSignatureModel.Create(Vector(lane), Vector(lane), Vector(lane)));

    public static MethodInstanceModel Create(CliTypeIdentity lane, int count) =>
        Method(count == 1 ? BroadcastToken : ElementsToken, "Create",
            MethodSignatureModel.Create(Vector(lane), [.. Enumerable.Repeat(lane, count)]));

    // Vector128.ToScalar(Vector128<T>): an intrinsic whose result is no vector.
    public static MethodInstanceModel ToScalar(CliTypeIdentity lane) =>
        Method(ToScalarToken, "ToScalar", MethodSignatureModel.Create(lane, Vector(lane)));

    // An operator of Vector128<T> on two vectors: + (AddToken), * (MultiplyToken) or - (SubtractToken).
    public static MethodInstanceModel Operator(int token, CliTypeIdentity lane) =>
        Method(token, "op", MethodSignatureModel.Create(Vector(lane), Vector(lane), Vector(lane)));

    // Vector128.As<TFrom, TTo> and its named forms.
    public static MethodInstanceModel Reinterpret(CliTypeIdentity from, CliTypeIdentity to) =>
        Method(ReinterpretToken, "As", MethodSignatureModel.Create(Vector(to), Vector(from)));

    // A PackedSimd method of vectors.
    public static MethodInstanceModel Packed(string name, CliTypeIdentity lane, int parameters) =>
        Method(PackedToken, name, MethodSignatureModel.Create(Vector(lane), [.. Enumerable.Repeat(Vector(lane), parameters)]));

    public static CilInstruction Load(long low, long high) => Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(low, high));

    public static CilInstruction Call(MethodInstanceModel method) => new(0, 0, CilOperation.Call, new CilOperand.MethodInstance(method));

    public static CilInstruction Argument() => new(0, 0, CilOperation.LoadArgument, new CilOperand.Index(1));

    public static CilInstruction Op(CilOperation operation, CilOperand? operand = null) =>
        new(0, 0, operation, operand ?? new CilOperand.None());

    // int32 literals, widened by conv.i8 for eight-byte lanes when asked, or int64 literals.
    public static CilInstruction[] Literals(long[] values, CliValueKind kind, bool widened) =>
    [
        .. values.SelectMany<long, CilInstruction>(value => kind == CliValueKind.I8
            ? widened
                ? [Op(CilOperation.LoadInt32, new CilOperand.ConstantI4((int)value)), Op(CilOperation.ConvertInt64)]
                : [Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(value))]
            : [Op(CilOperation.LoadInt32, new CilOperand.ConstantI4((int)value))]),
    ];

    // ldarg.0 (a vector), the instructions, ret; numbered from 0, with vector locals.
    public static CilMethodBody Body(CilInstruction[] instructions, int locals = 1)
    {
        CilInstruction[] all = [Op(CilOperation.LoadArgument, new CilOperand.Index(0)), .. instructions, Op(CilOperation.Return)];
        var vector = Vector(Lane("i4"));
        var method = new MethodDefinitionModel(new(Core, 0x06000010), new(Core, 0x02000010), "Run", true,
            MethodSignatureModel.Create(vector, vector, vector), 1);
        return new CilMethodBody(method, 20, [.. Enumerable.Repeat(CliValueKind.V128, locals)],
            [.. all.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);
    }

    public static string Bytes(CilOperand.VectorBytes value) =>
        string.Join(' ', Enumerable.Range(0, 16).Select(index => value[index].ToString("x2", CultureInfo.InvariantCulture)));

    public static string Lanes(CilOperand.VectorBytes value) =>
        string.Join(' ', Enumerable.Range(0, 16).Select(index => value[index]));

    public static ITypedStackValidator Validator()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    private static MethodInstanceModel Method(int token, string name, MethodSignatureModel signature) =>
        new(new MethodDefinitionModel(new(Core, token), new(Core, 0x02000001), name, true, signature, 1), Vectors, [], signature);

    public sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    public sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method.MetadataToken switch
            {
                ShuffleToken => RuntimeIntrinsic.SimdShuffle,
                BroadcastToken => RuntimeIntrinsic.SimdCreateBroadcast,
                ElementsToken => RuntimeIntrinsic.SimdCreateElements,
                ToScalarToken => RuntimeIntrinsic.SimdToScalar,
                AddToken => RuntimeIntrinsic.SimdAdd,
                MultiplyToken => RuntimeIntrinsic.SimdMultiply,
                SubtractToken => RuntimeIntrinsic.SimdSubtract,
                ReinterpretToken => RuntimeIntrinsic.SimdReinterpret,
                PackedToken => RuntimeIntrinsic.PackedSimdInstruction,
                _ => default,
            };
            return method.MetadataToken is >= ShuffleToken and <= PackedToken;
        }
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
