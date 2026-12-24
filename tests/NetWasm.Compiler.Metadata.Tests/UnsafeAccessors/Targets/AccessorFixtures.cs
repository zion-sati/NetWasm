// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors.Targets;

// The types, signatures and accessor methods the accessor actors' tests are written in.
internal static class AccessorFixtures
{
    internal static readonly AssemblyIdentity Home = new("Accessors");
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Home, "Test", "Owner", false);
    internal static readonly CliTypeIdentity Value = CliTypeIdentity.Named(Home, "Test", "Value", true);
    internal static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    internal static readonly CliTypeIdentity Nothing = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    internal static readonly CliTypeIdentity AnyObject =
        CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    internal static readonly CliTypeIdentity TypeVariable = CliTypeIdentity.GenericParameter(false, 0);

    internal static CliTypeIdentity ByRef(CliTypeIdentity type) => CliTypeIdentity.ManagedByReference(type);

    internal static MethodSignature<CliTypeIdentity> Signature(CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        new(new SignatureHeader(0), result, parameters.Length, 0, [.. parameters]);

    internal static MethodInstanceModel Accessor(params CliTypeIdentity[] typeArguments)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(Home, 0x06000001), new(Home, 0x02000001), "Access", true, signature, 0);
        return new(definition, CliTypeIdentity.GenericInstantiation(Owner, [.. typeArguments]), [], signature);
    }
}
