// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;
using NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.SignatureTypes;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeHandleResolverTests
{
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);

    private static CliTypeIdentity Family(string name) => CliTypeIdentity.Named(CoreLib, "System.Runtime.InteropServices", name, isValueType: false);

    [Fact]
    public void AClassBelongsToTheFamilyItDerivesFrom()
    {
        Assert.Equal(HandleKind.Safe, new NativeHandleKindFinder(new Bases(Family("SafeHandle"))).Find(HandleType));
        Assert.Equal(HandleKind.Critical, new NativeHandleKindFinder(new Bases(Family("CriticalHandle"))).Find(HandleType));
        Assert.Null(new NativeHandleKindFinder(new Bases(null)).Find(HandleType));
    }

    [Fact]
    public void AStructOrAnArrayIsNoHandle()
    {
        var finder = new NativeHandleKindFinder(new Bases(Family("SafeHandle")));

        Assert.Null(finder.Find(PairType));
        Assert.Null(finder.Find(CliTypeIdentity.SzArray(HandleType)));
    }

    [Fact]
    public void TheParameterlessConstructorMakesTheHandle()
    {
        Assert.Equal(0x06000004, Resolver(false, ("Open", false, 0), (".ctor", true, 0), (".ctor", false, 1), (".ctor", false, 0))
            .Resolve(HandleType, HandleKind.Safe, "result", Method).Definition.Key.MetadataToken);
    }

    [Fact]
    public void AHandleThatCannotBeMadeFailsTheBuild()
    {
        Rejects("A SafeHandle result must not be abstract", () =>
            Resolver(true).Resolve(HandleType, HandleKind.Safe, "result", Method));
        Rejects("A CriticalHandle out must have a parameterless constructor", () =>
            Resolver(false, (".ctor", false, 1)).Resolve(HandleType, HandleKind.Critical, "out", Method));
    }

    private static NativeHandleConstructorResolver Resolver(bool isAbstract, params (string Name, bool Static, int Parameters)[] methods)
    {
        var assembly = new AssemblyIdentity("Native");
        var type = new EntityKey(assembly, 0x02000001);
        var definitions = methods.Select((method, index) => new MethodDefinitionModel(new(assembly, 0x06000001 + index), type, method.Name,
            method.Static, new(CliValueKind.Void, [.. Enumerable.Repeat(CliValueKind.I4, method.Parameters)]), 0)).ToArray();
        var definition = new TypeDefinitionModel(type, "Native", "FileHandle", false, [], [.. definitions.Select(method => method.Key)])
        {
            IsAbstract = isAbstract,
        };
        return new NativeHandleConstructorResolver(new Definitions(definition), new FakeMethodRepository(definitions));
    }

    private sealed class Definitions(TypeDefinitionModel definition) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => definition;
    }

    private sealed class Bases(CliTypeIdentity? family) : IBaseTypeIdentityResolver
    {
        public CliTypeIdentity? GetBaseTypeIdentity(CliTypeIdentity type) => type.Equals(HandleType) ? family : null;
    }
}
