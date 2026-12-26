// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// One declared type and its methods, for the rules that find a method by its name and resolve it: a type's name formats
// as Namespace.Name, a call resolves to the method its operand names, and a resolved instance has the arguments asked for.
internal sealed class DeclaredTypeFixture : ITypeFinder, ITypeDefinitionResolver, IMethodRepository, IMethodInstanceResolver,
    ISymbolFormatter, ICalledMethodResolver
{
    internal static readonly AssemblyIdentity Assembly = new("Declared");
    private readonly ImmutableArray<MethodDefinitionModel> _methods;

    internal DeclaredTypeFixture(string typeNamespace, string typeName, params (string Name, bool IsStatic, MethodSignatureModel Signature)[] methods)
    {
        var type = new EntityKey(Assembly, 0x02000001);
        _methods = [.. methods.Select((method, index) =>
            new MethodDefinitionModel(new(Assembly, 0x06000001 + index), type, method.Name, method.IsStatic, method.Signature, 1))];
        Type = new(type, typeNamespace, typeName, false, [], [.. _methods.Select(static method => method.Key)]);
        Identity = CliTypeIdentity.Named(Assembly, typeNamespace, typeName, false);
    }

    internal TypeDefinitionModel Type { get; }

    internal CliTypeIdentity Identity { get; }

    // How many instances were resolved.
    internal int Resolved { get; private set; }

    internal CliGenericContext? Context { get; private set; }

    internal MethodInstanceModel Instance(int method, params CliTypeIdentity[] arguments) =>
        new(_methods[method], Identity, [.. arguments], _methods[method].Signature);

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        Assert.Equal(Type.FullName, fullName);
        return Type;
    }

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => Type;

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods.Single(method => method.Key == key);

    public MethodInstanceModel ResolveMethodInstance(
        AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
    {
        Assert.Equal(Assembly, source);
        Assert.Equal(0, ilOffset);
        Resolved++;
        Context = genericContext;
        var method = GetMethod(new(source, metadataToken));
        Assert.Equal(method.Name, methodDisplayName);
        return new(method, Identity, genericContext?.MethodArguments ?? [], method.Signature);
    }

    public string Format(EntityKey key) => Type.FullName;

    public string Format(MethodDefinitionModel method) => method.Name;

    public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
}
