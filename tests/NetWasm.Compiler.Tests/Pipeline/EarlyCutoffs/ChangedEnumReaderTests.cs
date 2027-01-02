// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ChangedEnumReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public class Plain { public static int Count; public static int Twice(int value) => value * 2; }
        public enum Kind { One, Two } public enum Other { Three }
        """);

    public void Dispose() => _program.Dispose();

    [Fact]
    public void AMemberThatComesOrGoesChangesItsEnum()
    {
        var (kind, other) = (Type("Kind"), Type("Other"));

        Assert.Equal(["Kind"], Read(added: [Field("Two")]));
        Assert.Equal(["Kind"], Read(returned: [Field("Two")]));
        Assert.Equal(["Other"], Read(removed: [new(0x04000099, "Gone", other, "Other")]));
        Assert.Equal(["Kind", "Other"], Read(added: [Field("One"), Field("Two")], removed: [new(0x04000099, "Gone", other, "Other")]));
        Assert.NotEqual(kind, other);
    }

    [Fact]
    public void AnotherMemberChangesNone()
    {
        Assert.Empty(Read());
        Assert.Empty(Read(added: [Field("Count"), Method("Twice")], returned: [Field("Count")], removed: [new(0x04000099, "Gone", Type("Plain"), "Plain"), new(0x06000099, "Gone", Type("Plain"), "Plain")]));
    }

    // An enum that comes or goes does so with its members.
    [Fact]
    public void AnEnumThatIsNewOrGoneIsNone()
    {
        Assert.Empty(Read(added: [Type("Kind"), Field("One"), Field("Two")]));
        Assert.Empty(Read(removed: [new(Type("Kind"), "Kind", Type("Kind"), "Kind"), new(Field("One"), "One", Type("Kind"), "Kind")]));
    }

    // The app has the table of the one that went, whose members may have been others.
    [Fact]
    public void AnEnumThatIsBackIsOne()
    {
        Assert.Equal(["Kind"], Read(returned: [Type("Kind"), Type("Plain"), Field("One"), Field("Two")]));
        Assert.Equal(["Kind"], Read(added: [Field("Two")], returned: [Type("Kind"), Field("One")]));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("request", () => new ChangedEnumReader().Read(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => new ChangedEnumReader().Read(Request(new("App", AssemblyInputChange.Extended, [])), null!));
    }

    private int Type(string name) => _program.Metadata.Types.Single(type => type.Name == name && type.Key.Assembly.Name == "App").Key.MetadataToken;

    private int Field(string name) => _program.Field(name).Key.MetadataToken;

    private int Method(string name) => _program.Metadata.Methods.Single(method => method.Name == name && method.Key.Assembly.Name == "App").Key.MetadataToken;

    private string[] Read(int[]? added = null, int[]? returned = null, RemovedDefinition[]? removed = null) =>
    [
        .. new ChangedEnumReader().Read(Request(new("App", AssemblyInputChange.Extended, []) { Added = [.. added ?? []], Returned = [.. returned ?? []], Removed = [.. removed ?? []] }), _program.Services)
            .Select(type => _program.Services.Types.GetTypeDefinition(type).Name).Order(StringComparer.Ordinal),
    ];

    private EarlyCutoffRequest Request(AssemblyInputDelta changes) => new(EmissionFixtures.Options, _program.Metadata, null!, StageFixtures.Inputs with { Changes = new([changes], 0) });
}
