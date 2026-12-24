// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// In-memory bodies for the element range tests: static void Run(int[] a, int n) with an int counter (local 0), an int
// array (local 1), an int (local 2), an object (local 3) and a long (local 4), validated by the typed stack validator;
// the InBoundsIndex mark and a registry and resolver that know it.
internal static class ElementRangeFixture
{
    public static readonly AssemblyIdentity Assembly = new("ElementRangeUnitTests");
    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity LongType = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    public static readonly CliTypeIdentity Object = CliTypeIdentity.Named(Assembly, "System", "Object", isValueType: false);
    public static readonly CliTypeIdentity Ints = CliTypeIdentity.SzArray(IntType);
    public static readonly CilOperand Element = new CilOperand.TypeIdentity(IntType);
    public static readonly MethodInstanceModel Run = Method(0x06000001, "Run", Void(), Ints, IntType);
    public static readonly MethodInstanceModel Mark = Method(0x06000002, "Of", IntType, IntType, Ints);

    public static CilMethodBody Body(ImmutableArray<CilInstruction> code, MethodInstanceModel? method = null)
    {
        method ??= Run;
        return new CilMethodBody(method.Definition, 8,
            [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I8], code)
        {
            MethodInstance = method,
            LocalSignatureTypes = [IntType, Ints, IntType, Object, LongType],
        };
    }

    public static ValidatedControlFlowGraph Validate(CilMethodBody body)
    {
        var program = new Program();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        return stacks.Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    public static MethodInstanceModel Method(int token, string name, CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name, true, signature, 0),
            CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false), [], signature);
    }

    private static CliTypeIdentity Void() => CliTypeIdentity.FromStackKind(CliValueKind.Void);

    // Knows the mark, and nothing else.
    public sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.InBoundsIndex;
            return method == Mark.Definition.Key;
        }
    }

    // Resolves the mark for any element type, recording the types it was asked for.
    public sealed class Methods : IVectorLoopMethodResolver
    {
        public List<(VectorLoopMethod Method, CliTypeIdentity Lane)> Resolved { get; } = [];

        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            Resolved.Add((method, lane));
            return Mark;
        }
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        // The methods' owner, a class, whose instance methods' receivers the validator types.
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => key == new EntityKey(Assembly, 0x02000001)
            ? new TypeDefinitionModel(key, "Test", "Owner", false, [], [])
            : throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
