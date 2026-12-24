// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

internal static class ConstrainedFixtures
{
    public static readonly AssemblyIdentity Assembly = new("in-memory");
    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4);
    public static readonly CliTypeIdentity LongType = CliTypeIdentity.Primitive("System.Int64", CliValueKind.I8);

    public static EntityKey Key(int token) => new(Assembly, token);

    public static CliTypeIdentity Named(string name, bool isValueType = false) =>
        CliTypeIdentity.Named(Assembly, "Fixtures", name, isValueType);

    public static TypeDefinitionModel Type(
        int token, bool isValueType, bool isSealed = false, bool isInterface = false, bool isEnum = false) =>
        new(Key(token), "Fixtures", "Type" + token, isValueType, [], [])
        {
            IsSealed = isSealed,
            IsInterface = isInterface,
            IsEnum = isEnum,
        };

    public static MethodDefinitionModel Method(
        int token, int declaringToken, string name = "Run", bool isStatic = false, int arity = 0,
        CliTypeIdentity? parameter = null) =>
        new(
            Key(token),
            Key(declaringToken),
            name,
            isStatic,
            new MethodSignatureModel(IntType, parameter is null ? [] : [parameter]),
            1)
        {
            GenericArity = arity,
        };

    public static MethodInstanceModel Instance(
        MethodDefinitionModel method, CliTypeIdentity declaringType, params CliTypeIdentity[] methodArguments) =>
        new(method, declaringType, [.. methodArguments], method.Signature);

    public static CilInstruction Prefix(CliTypeIdentity type, int offset = 0) =>
        new(offset, offset + 1, CilOperation.Constrained, new CilOperand.TypeIdentity(type));

    public static CilInstruction Call(CilOperation operation, CilOperand operand, int offset = 1) =>
        new(offset, offset + 1, operation, operand);

    public static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(Method(1, 2, "Host", true), 4, [CliValueKind.I4], [.. instructions]);

    // A site for a constrained call, whose parts a test overrides to put it in the shape it needs.
    public static ConstrainedCallSite Site(
        TypeDefinitionModel? concrete = null,
        MethodDefinitionModel? implementation = null,
        MethodDefinitionModel? declaration = null,
        CilOperation operation = CilOperation.Call,
        CilOperand? operand = null,
        CliTypeIdentity? constrained = null,
        int index = 5)
    {
        concrete ??= Type(100, true);
        declaration ??= Method(10, 20);
        implementation ??= Method(11, concrete.Key.MetadataToken);
        constrained ??= Named("Constrained", true);
        return new ConstrainedCallSite(
            index,
            Prefix(constrained, 7),
            Call(operation, operand ?? new CilOperand.Entity(declaration.Key), 8),
            constrained,
            concrete,
            declaration,
            implementation,
            [IntType],
            [LongType]);
    }

    public static ResolvedConstrainedCall Resolved(
        ConstrainedCallSite site, CliTypeIdentity? targetDeclaringType = null, MethodDefinitionModel? target = null) =>
        new(site, Instance(target ?? site.Implementation, targetDeclaringType ?? Named("Target")));
}

internal sealed class MapDefinitions(params (CliTypeIdentity Identity, TypeDefinitionModel Definition)[] map) : ITypeDefinitionResolver
{
    public List<CliTypeIdentity> Asked { get; } = [];

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
    {
        Asked.Add(identity);
        return map.First(entry => entry.Identity.Equals(identity)).Definition;
    }
}

internal sealed class MapMethods(params MethodDefinitionModel[] methods) : IMethodRepository
{
    public List<EntityKey> Asked { get; } = [];

    public MethodDefinitionModel GetMethod(EntityKey key)
    {
        Asked.Add(key);
        return methods.First(method => method.Key == key);
    }
}

internal sealed class RecordingTargets(MethodDefinitionModel implementation) : IConstrainedCallTargetResolver
{
    public ConstrainedCallTargetRequest? Request { get; private set; }

    public MethodDefinitionModel Resolve(ConstrainedCallTargetRequest request)
    {
        Request = request;
        return implementation;
    }
}

internal sealed class RejectingTargets : IConstrainedCallTargetResolver
{
    public MethodDefinitionModel Resolve(ConstrainedCallTargetRequest request) =>
        throw new InvalidOperationException("The call should not be resolved.");
}

internal sealed class RejectingMethods : IMethodRepository
{
    public MethodDefinitionModel GetMethod(EntityKey key) => throw new InvalidOperationException("No method should be read.");
}

internal sealed class RejectingDefinitions : ITypeDefinitionResolver
{
    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
        throw new InvalidOperationException("No type should be resolved.");
}

internal sealed class RecordingInstanceResolver : IMethodInstanceResolver
{
    public (AssemblyIdentity Source, int Token, string Name, int Offset, CliGenericContext? Context)? Asked { get; private set; }

    public MethodInstanceModel ResolveMethodInstance(
        AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
    {
        Asked = (source, metadataToken, methodDisplayName, ilOffset, genericContext);
        return Instance(Method(metadataToken, 3, methodDisplayName), Named("Resolved"));
    }
}

// Names every type the symbols are asked about, and a method as itself.
internal sealed class NamedSymbols(string declaringType) : ISymbolFormatter
{
    public string Format(EntityKey key) => declaringType;

    public string Format(MethodDefinitionModel method) => method.Name;
}

internal sealed class RecordingTypes(TypeDefinitionModel type) : ITypeFinder
{
    public List<string> Asked { get; } = [];

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        Asked.Add(fullName);
        return type;
    }
}

internal sealed class RejectingTypes : ITypeFinder
{
    public TypeDefinitionModel FindType(string fullName, string feature) => throw new InvalidOperationException("No type should be found.");
}

internal sealed class FixedIntrinsics(params (EntityKey Method, RuntimeIntrinsic Intrinsic)[] known) : IRuntimeIntrinsicRegistry
{
    public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
    {
        foreach (var entry in known)
        {
            if (entry.Method == method)
            {
                intrinsic = entry.Intrinsic;
                return true;
            }
        }
        intrinsic = default;
        return false;
    }
}

internal sealed class FixedBuilder(Func<MethodDefinitionModel, ImmutableArray<CliTypeIdentity>, ImmutableArray<CliTypeIdentity>, MethodInstanceModel> build) : IConstrainedInstanceBuilder
{
    public List<(MethodDefinitionModel Method, ImmutableArray<CliTypeIdentity> TypeArguments, ImmutableArray<CliTypeIdentity> MethodArguments)> Built { get; } = [];

    public MethodInstanceModel Build(
        MethodDefinitionModel method, ImmutableArray<CliTypeIdentity> typeArguments, ImmutableArray<CliTypeIdentity> methodArguments)
    {
        Built.Add((method, typeArguments, methodArguments));
        return build(method, typeArguments, methodArguments);
    }
}

internal sealed class NoStaticMethods : IStaticInterfaceMethodResolver
{
    public MethodInstanceModel? Resolve(CliTypeIdentity type, MethodInstanceModel declaration) => null;
}

internal sealed class RejectingBuilder : IConstrainedInstanceBuilder
{
    public MethodInstanceModel Build(
        MethodDefinitionModel method, ImmutableArray<CliTypeIdentity> typeArguments, ImmutableArray<CliTypeIdentity> methodArguments) =>
        throw new InvalidOperationException("No method should be instantiated.");
}

internal sealed class NoDispatch : IDispatchTargetResolver
{
    public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) => null;
}
