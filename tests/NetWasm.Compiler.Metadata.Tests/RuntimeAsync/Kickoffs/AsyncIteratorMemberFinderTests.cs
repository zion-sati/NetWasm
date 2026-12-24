// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Kickoffs;

// An iterator machine's members are the two its interfaces' explicit implementations name; one without both has none.
public sealed class AsyncIteratorMemberFinderTests
{
    [Fact]
    public void AMachineWithBothMembersGivesThem()
    {
        using var assembly = Machine("Iterator.MoveNextAsync", "Iterator.DisposeAsync", "Other");
        var reader = assembly.GetMetadataReader();
        var (machine, methods) = Read(reader);

        var members = new AsyncIteratorMemberFinder(new Iterators(new(machine, methods["Other"]))).Find(reader);

        Assert.Equal(new Dictionary<MethodDefinitionHandle, AsyncIteratorMember>
        {
            [methods["Iterator.MoveNextAsync"]] = new(machine, methods["Other"], methods["Iterator.MoveNextAsync"], false),
            [methods["Iterator.DisposeAsync"]] = new(machine, methods["Other"], methods["Iterator.MoveNextAsync"], true),
        }, members);
    }

    [Theory]
    [InlineData("Iterator.MoveNextAsync")]
    [InlineData("Iterator.DisposeAsync")]
    public void AMachineWithOneOfThemGivesNone(string only)
    {
        using var assembly = Machine(only);
        var reader = assembly.GetMetadataReader();
        var (machine, methods) = Read(reader);

        Assert.Empty(new AsyncIteratorMemberFinder(new Iterators(new(machine, methods[only]))).Find(reader));
    }

    [Fact]
    public void TheReaderIsRequired() =>
        Assert.Throws<ArgumentNullException>("reader", () => new AsyncIteratorMemberFinder(new Iterators(default)).Find(null!));

    private static PEReader Machine(params string[] names)
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("Iterators"), typeof(object).Assembly);
        var type = assembly.DefineDynamicModule("Iterators.dll").DefineType("Machine", TypeAttributes.Public);
        foreach (var name in names) type.DefineMethod(name, MethodAttributes.Public, typeof(void), []).GetILGenerator().Emit(OpCodes.Ret);
        type.CreateType();
        var stream = new MemoryStream();
        assembly.Save(stream);
        stream.Position = 0;
        return new(stream);
    }

    private static (TypeDefinitionHandle Machine, Dictionary<string, MethodDefinitionHandle> Methods) Read(MetadataReader reader)
    {
        var machine = reader.TypeDefinitions.Single(type => reader.GetString(reader.GetTypeDefinition(type).Name) == "Machine");
        return (machine, reader.GetTypeDefinition(machine).GetMethods().Where(method =>
            reader.GetString(reader.GetMethodDefinition(method).Name) != ".ctor")
            .ToDictionary(method => reader.GetString(reader.GetMethodDefinition(method).Name)));
    }

    private sealed class Iterators(AsyncStateMachineKickoff iterator) : IStateMachineKickoffFinder
    {
        public Dictionary<MethodDefinitionHandle, AsyncStateMachineKickoff> Find(MetadataReader reader) => new() { [default] = iterator };
    }
}
