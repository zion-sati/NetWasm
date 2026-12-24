// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// An instance field of an ordinary class holds its type's default wherever no IL writes it; a static field, or one the
// runtime writes, has no such default. UnwrittenInstanceFieldCorpusTests covers the owners the compiler builds without IL.
public sealed class InstanceFieldDefaultsTests
{
    private static readonly AssemblyIdentity Fixture = new("InstanceFieldDefaults");
    private static readonly EntityKey GaugeKey = new(Fixture, 0x02000001);
    private static readonly CliTypeIdentity Gauge = CliTypeIdentity.Named(Fixture, "Fixture", "Gauge", false);
    private static readonly FieldDefinitionModel Level = new(new(Fixture, 0x04000001), GaugeKey, "_level", CliValueKind.I4, false);
    private static readonly FieldDefinitionModel Shared = new(new(Fixture, 0x04000002), GaugeKey, "s_shared", CliValueKind.I4, true);
    private static readonly FieldDefinitionModel Written = new(new(Fixture, 0x04000003), GaugeKey, "_written", CliValueKind.I4, false);

    [Fact]
    public void AnUnwrittenInstanceFieldOfAClassLoadsItsDefault()
    {
        var defaults = Defaults();

        Assert.Equal(CilOperation.LoadInt32, defaults.Default(Level)?.Operation);
        Assert.Null(defaults.Default(Shared));
        Assert.Null(defaults.Default(Written));
    }

    [Fact]
    public void ItRejectsMissingCollaboratorsAndFields()
    {
        var facts = new Facts();
        Assert.Throws<ArgumentNullException>(() => new InstanceFieldDefaults(null!, facts, facts, facts, new ConstantFieldStorageReader(facts)));
        Assert.Throws<ArgumentNullException>(() => new InstanceFieldDefaults(facts, null!, facts, facts, new ConstantFieldStorageReader(facts)));
        Assert.Throws<ArgumentNullException>(() => new InstanceFieldDefaults(facts, facts, null!, facts, new ConstantFieldStorageReader(facts)));
        Assert.Throws<ArgumentNullException>(() => new InstanceFieldDefaults(facts, facts, facts, null!, new ConstantFieldStorageReader(facts)));
        Assert.Throws<ArgumentNullException>(() => new InstanceFieldDefaults(facts, facts, facts, facts, null!));
        Assert.Throws<ArgumentNullException>(() => Defaults().Default(null!));
    }

    private static InstanceFieldDefaults Defaults()
    {
        var facts = new Facts();
        return new(facts, facts, facts, facts, new ConstantFieldStorageReader(facts));
    }

    private sealed class Facts : ITypeIdentityResolver, ITypeDefinitionResolver, IBaseTypeResolver, IRuntimeWrittenFields
    {
        public CliTypeIdentity GetTypeIdentity(EntityKey type) => type == GaugeKey ? Gauge : throw new KeyNotFoundException(type.ToString());

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => identity == Gauge
            ? new(GaugeKey, "Fixture", "Gauge", false, [Level.Key, Shared.Key, Written.Key], [])
            : throw new KeyNotFoundException(identity.CanonicalName);

        public CliTypeIdentity? Resolve(CliTypeIdentity type) => null;

        public bool IsWritten(FieldDefinitionModel field) => field == Written;
    }
}
