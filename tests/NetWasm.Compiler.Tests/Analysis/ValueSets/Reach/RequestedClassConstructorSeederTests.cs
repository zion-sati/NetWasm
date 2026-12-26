// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Reach;

public sealed class RequestedClassConstructorSeederTests
{
    [Theory]
    [InlineData(RuntimeIntrinsic.RunClassConstructor, 2)]
    [InlineData(RuntimeIntrinsic.MemberReadField, 2)]
    [InlineData(RuntimeIntrinsic.StringLength, 0)]
    [InlineData(null, 0)]
    public void TheClassConstructorsStartOnceOneCanBeAskedFor(RuntimeIntrinsic? intrinsic, int started)
    {
        CliTypeIdentity[] types = [Node, Program];
        var starter = new Starter();
        new RequestedClassConstructorSeeder(new Intrinsics(intrinsic),
            new HashSet<RuntimeIntrinsic> { RuntimeIntrinsic.RunClassConstructor, RuntimeIntrinsic.MemberReadField }, types, starter).Seed(Take);
        Assert.Equal(types.Take(started), starter.Types);
    }

    [Fact]
    public void TheMethodIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new RequestedClassConstructorSeeder(new Intrinsics(null), new HashSet<RuntimeIntrinsic>(), [], new Starter()).Seed(null!));

    private sealed class Intrinsics(RuntimeIntrinsic? known) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = known.GetValueOrDefault();
            return known is not null && method == Take.Definition.Key;
        }
    }

    private sealed class Starter : IClassConstructorStarter
    {
        public List<CliTypeIdentity> Types { get; } = [];

        public void Start(CliTypeIdentity type) => Types.Add(type);
    }
}
