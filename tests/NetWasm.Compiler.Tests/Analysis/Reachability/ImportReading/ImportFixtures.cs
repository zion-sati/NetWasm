// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

// The program the import readers' tests describe.
internal static class ImportFixtures
{
    public static readonly AssemblyIdentity Assembly = new("imports");
    public static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    public static readonly CliTypeIdentity Nothing = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    public static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false);
    public static readonly CliTypeIdentity Any = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false);
    public static readonly CliTypeIdentity Bytes = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("u1", CliValueKind.I4));

    public static EntityKey Key(int token) => new(Assembly, token);

    public static CliTypeIdentity Named(string space, string name, bool isValueType = false) =>
        CliTypeIdentity.Named(Assembly, space, name, isValueType);

    public static TypeDefinitionModel Type(int token, string space, string name, params EntityKey[] methods) =>
        new(Key(token), space, name, false, [], [.. methods]);

    public static MethodDefinitionModel Method(int token, string name, MethodSignatureModel signature, bool isStatic = true) =>
        new(Key(token), Key(1000), name, isStatic, signature, 1);

    public static MethodInstanceModel Instance(MethodDefinitionModel method, params CliTypeIdentity[] arguments) =>
        new(method, Named("Fixtures", "Owner"), [.. arguments], method.Signature);

    public static ReachabilityImportRequest Request(MethodDefinitionModel method, bool outward = false, bool entry = false) =>
        new(Instance(method), outward, entry);
}

internal sealed class NamedTypes : ITypeFinder
{
    public List<string> Asked { get; } = [];

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        Asked.Add(fullName);
        var split = fullName.LastIndexOf('.');
        return ImportFixtures.Type(2000 + Asked.Count, fullName[..split], fullName[(split + 1)..]);
    }
}

internal sealed class Definitions(Func<CliTypeIdentity, TypeDefinitionModel>? resolve = null) : ITypeDefinitionResolver
{
    public List<CliTypeIdentity> Asked { get; } = [];

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
    {
        Asked.Add(identity);
        return resolve?.Invoke(identity) ?? ImportFixtures.Type(3000 + Asked.Count, "Fixtures", "Resolved");
    }
}

internal sealed class Methods(params MethodDefinitionModel[] methods) : IMethodRepository
{
    public MethodDefinitionModel GetMethod(EntityKey key) => Array.Find(methods, method => method.Key == key)!;
}

internal sealed class NamedConversions : IJavaScriptConversionResolver
{
    public List<string> Asked { get; } = [];

    public MethodInstanceModel Resolve(string name)
    {
        Asked.Add(name);
        return ImportFixtures.Instance(ImportFixtures.Method(4000 + Asked.Count, name, MethodSignatureModel.Create(CliValueKind.Void)));
    }
}
