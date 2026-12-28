// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// Runs method bodies of integers, floating numbers, arrays and vectors on the desktop runtime, calling its Vector128, so a
// rewritten body can be compared with the one it came from.
internal sealed class DesktopCilRunner : IVectorLoopMethodResolver
{
    private static readonly AssemblyIdentity Assembly = new("desktop");
    private readonly Dictionary<int, MethodInfo> _methods = [];

    // The vectors loaded since the last reset, by any body of this thread.
    [field: ThreadStatic]
    public static int Loads { get; set; }

    public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
    {
        var target = Desktop(method, TypeOf(lane));
        var token = 0x06000001 + _methods.Count;
        _methods.Add(token, target);
        var vector = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Runtime.Intrinsics", "Vector128`1", isValueType: true), [lane]);
        var signature = MethodSignatureModel.Create(vector);
        return new(new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000001), method.Name, true, signature, 1), vector, [], signature);
    }

    public T Compile<T>(CilMethodBody body) where T : Delegate
    {
        var invoke = typeof(T).GetMethod("Invoke")!;
        var method = new DynamicMethod("Run", invoke.ReturnType, [.. invoke.GetParameters().Select(static parameter => parameter.ParameterType)],
            typeof(DesktopCilRunner).Module, skipVisibility: true);
        var il = method.GetILGenerator();
        foreach (var local in body.LocalSignatureTypes) il.DeclareLocal(TypeOf(local));
        var labels = body.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset).Distinct().ToDictionary(static offset => offset, _ => il.DefineLabel());
        foreach (var instruction in body.Instructions)
        {
            if (labels.TryGetValue(instruction.Offset, out var label)) il.MarkLabel(label);
            Emit(il, instruction, labels);
        }
        return method.CreateDelegate<T>();
    }

    private void Emit(ILGenerator il, CilInstruction instruction, Dictionary<int, Label> labels)
    {
        switch (instruction.Operand)
        {
            case CilOperand.BranchTarget target:
                il.Emit(OpCodeOf(instruction.Operation), labels[target.Offset]);
                break;
            case CilOperand.Index index:
                il.Emit(OpCodeOf(instruction.Operation), (short)index.Value);
                break;
            case CilOperand.ConstantI4 constant:
                il.Emit(OpCodes.Ldc_I4, constant.Value);
                break;
            case CilOperand.ConstantI8 constant:
                il.Emit(OpCodes.Ldc_I8, constant.Value);
                break;
            case CilOperand.TypeIdentity type:
                il.Emit(OpCodeOf(instruction.Operation), TypeOf(type.Value));
                break;
            case CilOperand.FieldInstance field:
                il.Emit(OpCodeOf(instruction.Operation), typeof(NumberList).GetField(field.Value.Definition.Name)!);
                break;
            case CilOperand.MethodInstance method:
                il.Emit(OpCodes.Call, _methods[method.Value.Definition.Key.MetadataToken]);
                break;
            default:
                il.Emit(OpCodeOf(instruction.Operation));
                break;
        }
    }

    private static OpCode OpCodeOf(CilOperation operation) => operation switch
    {
        CilOperation.Nop => OpCodes.Nop,
        CilOperation.Duplicate => OpCodes.Dup,
        CilOperation.LoadLocal => OpCodes.Ldloc,
        CilOperation.StoreLocal => OpCodes.Stloc,
        CilOperation.LoadArgument => OpCodes.Ldarg,
        CilOperation.LoadArrayLength => OpCodes.Ldlen,
        CilOperation.LoadField => OpCodes.Ldfld,
        CilOperation.LoadArrayElement => OpCodes.Ldelem,
        CilOperation.StoreArrayElement => OpCodes.Stelem,
        CilOperation.ConvertInt32 => OpCodes.Conv_I4,
        CilOperation.ConvertInt64 => OpCodes.Conv_I8,
        CilOperation.ConvertFloat32 => OpCodes.Conv_R4,
        CilOperation.ConvertFloat64 => OpCodes.Conv_R8,
        CilOperation.ConvertNativeInt => OpCodes.Conv_I,
        CilOperation.ConvertNativeUInt => OpCodes.Conv_U,
        CilOperation.Add => OpCodes.Add,
        CilOperation.AddChecked => OpCodes.Add_Ovf,
        CilOperation.Subtract => OpCodes.Sub,
        CilOperation.Multiply => OpCodes.Mul,
        CilOperation.MultiplyChecked => OpCodes.Mul_Ovf,
        CilOperation.Divide => OpCodes.Div,
        CilOperation.BitwiseAnd => OpCodes.And,
        CilOperation.BitwiseOr => OpCodes.Or,
        CilOperation.BitwiseXor => OpCodes.Xor,
        CilOperation.CompareEqual => OpCodes.Ceq,
        CilOperation.CompareLessThanSigned => OpCodes.Clt,
        CilOperation.CompareLessThanUnsigned => OpCodes.Clt_Un,
        CilOperation.CompareGreaterThanSigned => OpCodes.Cgt,
        CilOperation.CompareGreaterThanUnsigned => OpCodes.Cgt_Un,
        CilOperation.Branch => OpCodes.Br,
        CilOperation.BranchIfTrue => OpCodes.Brtrue,
        CilOperation.BranchIfFalse => OpCodes.Brfalse,
        CilOperation.BranchIfEqual => OpCodes.Beq,
        CilOperation.BranchIfNotEqual => OpCodes.Bne_Un,
        CilOperation.BranchIfLessThanSigned => OpCodes.Blt,
        CilOperation.BranchIfLessThanUnsigned => OpCodes.Blt_Un,
        CilOperation.BranchIfLessThanOrEqualSigned => OpCodes.Ble,
        CilOperation.BranchIfLessThanOrEqualUnsigned => OpCodes.Ble_Un,
        CilOperation.BranchIfGreaterThanSigned => OpCodes.Bgt,
        CilOperation.BranchIfGreaterThanUnsigned => OpCodes.Bgt_Un,
        CilOperation.BranchIfGreaterThanOrEqualSigned => OpCodes.Bge,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => OpCodes.Bge_Un,
        CilOperation.Return => OpCodes.Ret,
        _ => throw new NotSupportedException(operation.ToString()),
    };

    private static Type TypeOf(CliTypeIdentity type) => type.Shape switch
    {
        CliTypeShape.GenericInstantiation => typeof(Vector128<>).MakeGenericType(TypeOf(type.TypeArguments[0])),
        CliTypeShape.SzArray => TypeOf(type.ElementType!).MakeArrayType(),
        _ => type.CanonicalName == "primitive:u1" ? typeof(byte) : type.StackKind switch
        {
            CliValueKind.I4 => typeof(int),
            CliValueKind.I8 => typeof(long),
            CliValueKind.F4 => typeof(float),
            CliValueKind.F8 => typeof(double),
            CliValueKind.ManagedReference => typeof(NumberList),
            _ => throw new NotSupportedException(type.CanonicalName),
        },
    };

    private static MethodInfo Desktop(VectorLoopMethod method, Type lane)
    {
        if (method == VectorLoopMethod.InBoundsIndex) return Generic(typeof(DesktopCilRunner), nameof(InBounds), 2);
        if (method == VectorLoopMethod.Load) return Generic(typeof(DesktopCilRunner), nameof(Load), 2);
        if (method == VectorLoopMethod.CreateInt32) return Single(typeof(Vector128), static method => method.GetParameters() is { Length: 4 } four && four[0].ParameterType == typeof(int));
        if (method == VectorLoopMethod.Broadcast) return Single(typeof(Vector128), static method => method.IsGenericMethod && method.GetParameters() is [{ ParameterType.IsGenericMethodParameter: true }]).MakeGenericMethod(lane);
        if (method.Name is "WidenLower" or "WidenUpper") return typeof(Vector128).GetMethod(method.Name, [typeof(Vector128<int>)])!;
        if (method is VectorLoopOperator)
        {
            // A shift takes a vector and an int, and has no other overload.
            return typeof(Vector128<>).MakeGenericType(lane).GetMethods().Single(candidate => candidate.Name == method.Name &&
                (candidate.Name.EndsWith("Shift", StringComparison.Ordinal) || candidate.GetParameters().All(static parameter => parameter.ParameterType.IsGenericType)));
        }
        return method == VectorLoopMethod.ArrayData
            ? Single(typeof(MemoryMarshal), static method => method.IsGenericMethod).MakeGenericMethod(lane)
            : Generic(typeof(Vector128), method.Name, method == VectorLoopMethod.Sum ? 1 : 2);

        MethodInfo Generic(Type owner, string name, int parameters) =>
            owner.GetMethods().Single(candidate => candidate.Name == name && candidate.IsGenericMethod && candidate.GetParameters().Length == parameters)
                .MakeGenericMethod(lane);

        MethodInfo Single(Type owner, Func<MethodInfo, bool> matches) =>
            owner.GetMethods().Single(candidate => candidate.Name == method.Name && matches(candidate));
    }

    public static Vector128<T> Load<T>(ref T source, nuint offset)
    {
        Loads++;
        return Vector128.LoadUnsafe(ref source, offset);
    }

    // A mark stands for no check, so a wrong one fails here.
    public static int InBounds<T>(int index, T[] array) =>
        (uint)index < (uint)array.Length ? index : throw new InvalidOperationException("The index is marked, and out of bounds.");

    // A list of numbers, as its enumerator reads one.
    internal sealed class NumberList
    {
        public int[]? Items;
        public int Size;
        public int Version;
    }
}
