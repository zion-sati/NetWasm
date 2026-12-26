// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;
using NetWasm.Compiler.Metadata.Tests.TypeNames;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Methods;

public sealed class RuntimeAsyncDeclarationReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("A");
    private static readonly CliTypeIdentity Task = CliTypeIdentity.Named(Assembly, "System.Threading.Tasks", "Task", false);
    private static readonly MethodDefinitionHandle Method = MetadataTokens.MethodDefinitionHandle(1);
    private static readonly MethodDefinitionHandle MoveNext = MetadataTokens.MethodDefinitionHandle(2);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMethodWrittenAsRuntimeAsyncHasABodyBesideItWhenItHasOne(bool hasBody)
    {
        var declaration = Read((MethodImplAttributes)0x2000, hasBody ? 0 : -1, "AsyncTaskMethodBuilder", iterator: true);

        Assert.Equal(new RuntimeAsyncDeclaration(true, hasBody ? new EntityKey(Assembly, RuntimeAsyncBodies.Token(0x06000001)) : null, null, null),
            declaration);
    }

    [Theory]
    [InlineData("AsyncTaskMethodBuilder", false, true)]
    [InlineData("AsyncTaskMethodBuilder", true, false)]
    [InlineData("AsyncVoidMethodBuilder", false, false)]
    [InlineData(null, false, false)]
    public void AStateMachineOverATaskBuilderIsRewrittenExceptAStructs(string? builder, bool declaresValueType, bool rewritten) =>
        Assert.Equal(rewritten ? new(true, null, new EntityKey(Assembly, 0x06000002), null) : default(RuntimeAsyncDeclaration),
            Read(default, 0, builder, machine: true, declaresValueType: declaresValueType));

    // A compiler other than Roslyn may wait for the task in the method that starts the machine, and return nothing.
    [Theory]
    [InlineData("System", "Void")]
    [InlineData("System.Threading.Tasks", "ValueTask")]
    public void AMethodThatDoesNotReturnItsMachinesTaskKeepsTheMachine(string typeNamespace, string returned) =>
        Assert.Equal(default, Read(default, 0, "AsyncTaskMethodBuilder", machine: true,
            returned: CliTypeIdentity.Named(Assembly, typeNamespace, returned, true)));

    [Theory]
    [InlineData("AsyncIteratorMethodBuilder", true)]
    [InlineData("AsyncTaskMethodBuilder", false)]
    [InlineData(null, false)]
    public void AnIteratorMachinesMemberIsRewritten(string? builder, bool rewritten)
    {
        var declaration = Read(default, 0, builder, iterator: true);

        Assert.Equal((rewritten, rewritten), (declaration.IsRuntimeAsync, declaration.IteratorMember is not null));
    }

    [Fact]
    public void AnyOtherMethodIsNone()
    {
        Assert.Equal(default, Read(default, 0, "AsyncTaskMethodBuilder"));
        Assert.Throws<ArgumentNullException>("tables", () => new RuntimeAsyncDeclarationReader(new Builder(null)).Read(null!, false, Method, Task));
        Assert.Throws<ArgumentNullException>("returned", () => Read(default, 0, null, returned: null!));
    }

    private static RuntimeAsyncDeclaration Read(MethodImplAttributes implementation, int body, string? builder, bool machine = false,
        bool iterator = false, bool declaresValueType = false) =>
        Read(implementation, body, builder, Task, machine, iterator, declaresValueType);

    private static RuntimeAsyncDeclaration Read(MethodImplAttributes implementation, int body, string? builder, CliTypeIdentity returned,
        bool machine = false, bool iterator = false, bool declaresValueType = false)
    {
        using var metadata = TypeNameFixture.Read(added =>
        {
            foreach (var _ in new[] { Method, MoveNext })
                added.AddMethodDefinition(default, implementation, added.GetOrAddString("Run"), default, body, MetadataTokens.ParameterHandle(1));
        }, methodBodies: 0x2000);
        var reader = metadata.GetMetadataReader();
        var type = MetadataTokens.TypeDefinitionHandle(1);
        var tables = new AssemblyDefinitionTables(reader, Assembly, DefinitionTokens.Image, DefinitionNames.Image, SignatureTypeProviderFactory.Create(Assembly, reader),
            new Dictionary<int, Constant>(), new Dictionary<int, NativeImportDeclaration>(), new Dictionary<int, NativeVariadicCall>(),
            machine ? new Dictionary<MethodDefinitionHandle, AsyncStateMachineKickoff> { [Method] = new(type, MoveNext) } : new Dictionary<MethodDefinitionHandle, AsyncStateMachineKickoff>(),
            iterator ? new Dictionary<MethodDefinitionHandle, AsyncIteratorMember> { [Method] = new(type, MoveNext, Method, false) } : new Dictionary<MethodDefinitionHandle, AsyncIteratorMember>(),
            false);
        return new RuntimeAsyncDeclarationReader(new Builder(builder is null ? null : CliTypeIdentity.Named(Assembly,
            "System.Runtime.CompilerServices", builder, true))).Read(tables, declaresValueType, Method, returned);
    }

    private sealed class Builder(CliTypeIdentity? type) : IStateMachineBuilderReader
    {
        public CliTypeIdentity? Read(MetadataReader reader, TypeDefinitionHandle machine, SignatureTypeProvider signatures) => type;
    }
}
