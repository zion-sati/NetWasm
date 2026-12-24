// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// In-memory bodies shaped as inlined Matrix4x4 operators leave them, for the struct view finder and use reader tests:
// Matrix, Impl and Lanes are 16-byte structs, Wide 32, Opaque has no plain size; As and AsRef are the intrinsics.
internal static class StructViewBodies
{
    public static readonly AssemblyIdentity Assembly = new("StructViewUnitTests");
    public static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Matrix = Value("Matrix");
    public static readonly CliTypeIdentity Impl = Value("Impl");
    public static readonly CliTypeIdentity Lanes = Value("Lanes");
    public static readonly CliTypeIdentity Wide = Value("Wide");
    public static readonly CliTypeIdentity Opaque = Value("Opaque");
    public static readonly EntityKey AsKey = new(Assembly, 0x06000010);
    public static readonly EntityKey AsRefKey = new(Assembly, 0x06000011);
    public static readonly EntityKey OtherKey = new(Assembly, 0x06000012);

    public static readonly CilOperand MatrixAsImpl = View(AsKey, [Matrix, Impl], Matrix, Impl);
    public static readonly CilOperand ImplAsMatrix = View(AsKey, [Impl, Matrix], Impl, Matrix);
    public static readonly CilOperand MatrixAsLanes = View(AsKey, [Matrix, Lanes], Matrix, Lanes);
    public static readonly CilOperand MatrixAsMatrix = View(AsKey, [Matrix, Matrix], Matrix, Matrix);
    public static readonly CilOperand MatrixAsWide = View(AsKey, [Matrix, Wide], Matrix, Wide);
    public static readonly CilOperand OpaqueAsImpl = View(AsKey, [Opaque, Impl], Opaque, Impl);
    public static readonly CilOperand MatrixRef = View(AsRefKey, [Matrix], Matrix, Matrix);
    public static readonly CilOperand MatrixOther = View(OtherKey, [Matrix, Impl], Matrix, Impl);
    public static readonly CilOperand MatrixType = new CilOperand.TypeIdentity(Matrix);
    public static readonly CilOperand ImplType = new CilOperand.TypeIdentity(Impl);

    // Matrix m = source as Matrix; return m as Impl: m takes Impl, the load into it reads Impl, and its view goes.
    // The body's validated graph and value origins, as the retyper reads them.
    public static StructViewBody Analyze(CilMethodBody body)
    {
        var validated = Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return new StructViewBody(body, validated, new StackValueOriginAnalysis().Analyze(validated));
    }

    public static ITypedStackValidator Validator()
    {
        var repository = new Repository();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(repository, repository, repository);
    }

    // static Impl Run(Impl source, Matrix other, int flag): the code, with these locals.
    public static CilMethodBody Body(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(Impl, Impl, Matrix, Int32), 1);
        return new(method, 8, [.. locals.Select(static local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    // ref TTo Call<TFrom, TTo>(ref TFrom source).
    public static CilOperand.MethodInstance View(EntityKey key, ImmutableArray<CliTypeIdentity> arguments, CliTypeIdentity from, CliTypeIdentity to)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.ManagedByReference(to), CliTypeIdentity.ManagedByReference(from));
        var definition = new MethodDefinitionModel(key, new(Assembly, 0x02000001), "Call", true, signature, 1)
        {
            GenericArity = arguments.Length,
        };
        return new CilOperand.MethodInstance(new MethodInstanceModel(definition, Value("Unsafe"), arguments, signature));
    }

    public static CliTypeIdentity Value(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, isValueType: true);

    // Matrix, Impl and Lanes are 16 bytes, Wide 32; Opaque has no plain size.
    public sealed class Sizes : IPlainStructSizes
    {
        public int? Size(CliTypeIdentity type) => type == Wide ? 32 : type == Opaque ? null : 16;
    }

    public sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == AsKey ? RuntimeIntrinsic.UnsafeAs : RuntimeIntrinsic.UnsafeAsRefManaged;
            return method == AsKey || method == AsRefKey;
        }
    }

    public sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
