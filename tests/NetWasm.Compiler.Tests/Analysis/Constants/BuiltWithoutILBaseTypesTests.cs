// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// The types whose objects the compiler or runtime builds without IL, found by name once, with every base type of
// theirs; a chain stops at a type another chain already gave.
public sealed class BuiltWithoutILBaseTypesTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly EntityKey Shared = new(CoreLib, 0x02000100);
    private static readonly EntityKey Root = new(CoreLib, 0x02000101);
    private static readonly EntityKey Unrelated = new(CoreLib, 0x02000200);

    [Fact]
    public void EachBuiltTypeAndItsBaseTypesAreIn()
    {
        var types = new Types();
        var chains = new Chains();
        var built = new BuiltWithoutILBaseTypes(BuiltWithoutILBaseTypes.EveryName, types, chains, chains);
        Assert.True(built.Contains(Shared));
        Assert.True(built.Contains(Root));
        // Every name of both lists is asked for in turn, on the first question, and each one's type is in.
        Assert.Equal([.. InstanceFieldDefaults.BuiltWithoutIL, .. RuntimeWrittenFields.WholeTypeNames], types.Asked);
        var distinct = types.Asked.Distinct().Count();
        for (var token = 1; token <= distinct; token++) Assert.True(built.Contains(new(CoreLib, token)));
        Assert.False(built.Contains(Unrelated));
        // Only the first chain goes past the shared base; each later one stops there, after its own type, and a name
        // on both lists stops at its own type the second time.
        Assert.Equal(3 + (distinct - 1) * 2 + (types.Asked.Count - distinct), chains.Pulled);
        // Later questions look up no name again.
        var asked = types.Asked.Count;
        Assert.True(built.Contains(Shared));
        Assert.Equal(asked, types.Asked.Count);
    }

    // A barebones library need not declare tasks or delegates: only the string is asked for.
    [Fact]
    public void ABarebonesProgramHasOnlyStrings()
    {
        var types = new Types();
        var chains = new Chains();
        Assert.True(new BuiltWithoutILBaseTypes(BuiltWithoutILBaseTypes.BarebonesNames, types, chains, chains).Contains(Shared));
        Assert.Equal(["System.String"], types.Asked);
    }

    // Each new name's type gets the next token; a name asked again gets its own again.
    private sealed class Types : ITypeFinder
    {
        private readonly Dictionary<string, int> _tokens = [];

        public List<string> Asked { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked.Add(fullName);
            if (!_tokens.TryGetValue(fullName, out var token)) _tokens[fullName] = token = _tokens.Count + 1;
            return new(new(CoreLib, token), "System", fullName, false, ImmutableArray<EntityKey>.Empty, ImmutableArray<EntityKey>.Empty);
        }
    }

    // A type's identity names its key; its chain is its own key, the shared base, then the root.
    private sealed class Chains : ITypeIdentityResolver, IBaseTypeChainReader
    {
        private readonly Dictionary<CliTypeIdentity, EntityKey> _keys = [];

        public int Pulled { get; private set; }

        public CliTypeIdentity GetTypeIdentity(EntityKey type)
        {
            var identity = CliTypeIdentity.Named(CoreLib, "System", $"Built{type.MetadataToken}", false);
            _keys[identity] = type;
            return identity;
        }

        public IEnumerable<EntityKey> Read(CliTypeIdentity type)
        {
            Pulled++;
            yield return _keys[type];
            Pulled++;
            yield return Shared;
            Pulled++;
            yield return Root;
        }
    }
}
