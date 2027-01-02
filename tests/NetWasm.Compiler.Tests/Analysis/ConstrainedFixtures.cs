// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// The methods, types and requests the constrained call target tests share.
internal static class ConstrainedFixtures
{
    public static readonly AssemblyIdentity Assembly = new("Constrained");

    public static readonly CliTypeIdentity RefA = CliTypeIdentity.Named(Assembly, "", "RefA", false);

    public static readonly CliTypeIdentity RefB = CliTypeIdentity.Named(Assembly, "", "RefB", false);

    public static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    public static readonly CliTypeIdentity Long = CliTypeIdentity.FromStackKind(CliValueKind.I8);

    public static MethodSignatureModel Signature(CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        new(result, [.. parameters]);

    public static MethodDefinitionModel Method(
        int token, string name, MethodSignatureModel signature, bool isStatic = false, bool isVirtual = false, bool body = true, int arity = 0) =>
        new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), name, isStatic, signature, body ? 1 : 0)
        {
            IsVirtual = isVirtual,
            GenericArity = arity,
        };

    public static TypeDefinitionModel Type(
        int token, string ns, string name, bool isValueType, bool isEnum = false, MethodDefinitionModel[]? methods = null) =>
        new(new(Assembly, 0x02000000 + token), ns, name, isValueType, [], [.. (methods ?? []).Select(static method => method.Key)])
        {
            IsEnum = isEnum,
        };

    public static ConstrainedCallTargetRequest Request(
        TypeDefinitionModel concrete, MethodDefinitionModel declaration, CliTypeIdentity? constrained = null,
        MethodSignatureModel? call = null) =>
        new(constrained ?? CliTypeIdentity.Named(Assembly, concrete.Namespace, concrete.Name, concrete.IsValueType),
            concrete, declaration, call ?? declaration.Signature, [], []);

    public static MethodInstanceModel Instance(MethodDefinitionModel method) =>
        new(method, CliTypeIdentity.Named(Assembly, "", "Owner", false), [], method.Signature);
}

internal sealed class MethodTable(params MethodDefinitionModel[] methods) : IMethodRepository
{
    public MethodDefinitionModel GetMethod(EntityKey key) => methods.Single(method => method.Key == key);
}

internal sealed class TypeTable(params TypeDefinitionModel[] types) : ITypeFinder
{
    public List<string> Asked { get; } = [];

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        Asked.Add(fullName);
        return types.Single(type => (type.Namespace.Length == 0 ? type.Name : type.Namespace + "." + type.Name) == fullName);
    }
}

// What a candidate or declaration matches is set by the test, by method key.
internal sealed class FixedMatchers : IConstrainedSignatureMatcher, IConstrainedStackMatcher
{
    public HashSet<EntityKey> Exact { get; } = [];

    public HashSet<EntityKey> Stack { get; } = [];

    public HashSet<EntityKey> Declarations { get; } = [];

    bool IConstrainedSignatureMatcher.Matches(MethodDefinitionModel candidate, ConstrainedCallTargetRequest request) => Exact.Contains(candidate.Key);

    bool IConstrainedSignatureMatcher.Matches(MethodInstanceModel declaration, ConstrainedCallTargetRequest request) =>
        Declarations.Contains(declaration.Definition.Key);

    bool IConstrainedStackMatcher.Matches(MethodDefinitionModel candidate, ConstrainedCallTargetRequest request) => Stack.Contains(candidate.Key);
}
