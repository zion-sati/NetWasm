// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// The core library's queries a fact reducer or the value sets answer are queries; a method of either name elsewhere, an instance method of that name, or any other method is not. A query's
// type is looked up once, and only when a method of its name is asked about.
public sealed class ProgramFactQueriesTests
{
    private static readonly AssemblyIdentity CoreLib = new("CoreLibFactQueries");
    private static readonly EntityKey RuntimeAsyncKey = new(CoreLib, 0x02000001);
    private static readonly EntityKey MonitorKey = new(CoreLib, 0x02000002);
    private static readonly EntityKey OtherKey = new(CoreLib, 0x02000003);
    private static readonly EntityKey MembersKey = new(CoreLib, 0x02000004);
    private static readonly MethodDefinitionModel Contexts = Method(0x06000001, RuntimeAsyncKey, "ContextsMayChange");
    private static readonly MethodDefinitionModel Ownership = Method(0x06000002, MonitorKey, "OwnershipObserved");
    private static readonly MethodDefinitionModel Other = Method(0x06000003, RuntimeAsyncKey, "IsSuspending");
    private static readonly MethodDefinitionModel ElsewhereContexts = Method(0x06000004, OtherKey, "ContextsMayChange");
    private static readonly MethodDefinitionModel Structs = Method(0x06000006, MembersKey, "MembersMayChangeStructs");
    private static readonly MethodDefinitionModel StructBox = Method(0x06000007, MembersKey, "IsChangeableStruct");
    private static readonly MethodDefinitionModel Nullables = Method(0x06000008, MembersKey, "MembersMayChangeNullables");
    private static readonly MethodDefinitionModel InstanceOwnership = Method(0x06000005, MonitorKey, "OwnershipObserved", false);

    [Fact]
    public void TheCoreLibrarysQueriesAreQueries()
    {
        var types = new Types();
        var queries = new ProgramFactQueries(types, new Methods());

        Assert.False(queries.IsQuery(Other));
        Assert.False(queries.IsQuery(InstanceOwnership));
        Assert.Equal(0, types.Lookups);
        Assert.True(queries.IsQuery(Contexts));
        Assert.False(queries.IsQuery(ElsewhereContexts));
        Assert.True(queries.IsQuery(Ownership));
        Assert.True(queries.IsQuery(Contexts));
        Assert.True(queries.IsQuery(Structs));
        Assert.True(queries.IsQuery(StructBox));
        Assert.True(queries.IsQuery(Nullables));
        Assert.Equal(5, types.Lookups);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ProgramFactQueries(null!, new Methods()));
        Assert.Throws<ArgumentNullException>(() => new ProgramFactQueries(new Types(), null!));
        Assert.Throws<ArgumentNullException>(() => new ProgramFactQueries(new Types(), new Methods()).IsQuery(null!));
    }

    private static MethodDefinitionModel Method(int token, EntityKey owner, string name, bool isStatic = true) =>
        new(new(CoreLib, token), owner, name, isStatic, new MethodSignatureModel(CliTypeIdentity.Primitive("bool", CliValueKind.I4), []), 0);

    private sealed class Types : ITypeFinder
    {
        public int Lookups { get; private set; }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Lookups++;
            return fullName switch
            {
                "System.Runtime.CompilerServices.RuntimeAsync" => new(RuntimeAsyncKey, "System.Runtime.CompilerServices",
                    "RuntimeAsync", false, [], [Other.Key, Contexts.Key]),
                "System.Threading.Monitor" => new(MonitorKey, "System.Threading", "Monitor", false, [],
                    [InstanceOwnership.Key, Ownership.Key]),
                "System.Runtime.CompilerServices.RuntimeMemberExecution" => new(MembersKey, "System.Runtime.CompilerServices",
                    "RuntimeMemberExecution", false, [], [Structs.Key, StructBox.Key, Nullables.Key]),
                _ => throw new KeyNotFoundException(fullName),
            };
        }
    }

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { Contexts, Ownership, Structs, StructBox, Nullables, Other, ElsewhereContexts, InstanceOwnership }.Single(method => method.Key == key);
    }
}
