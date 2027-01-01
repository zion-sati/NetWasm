// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ChangedMemberReaderTests : IDisposable
{
    private const int Gone = 0x02000009;

    private readonly LoadedFields _program = new("""
        public class Plain { public static int Old = 3; public static int Size => 4; public static int Later() => 5; public static event System.Action Told; }
        """);

    public void Dispose() => _program.Dispose();

    [Theory]
    [InlineData(false, "is new")]
    [InlineData(true, "is back")]
    public void AMemberThatComesHasItsKindAndItsName(bool back, string change)
    {
        int[] tokens = [Field, Method, Property, Event, Type];

        Assert.Equal([new(new(MemberLookupKind.Field, "Old"), $"Plain.Old {change}"), new(new(MemberLookupKind.Method, "Later"), $"Plain.Later {change}"),
            new(new(MemberLookupKind.Property, "Size"), $"Plain.Size {change}"), .. back ? [new ChangedMember(new(MemberLookupKind.Type, "Plain"), "Plain is back")] : Array.Empty<ChangedMember>()], Read(back ? new() { Returned = [.. tokens] } : new() { Added = [.. tokens[..4]] }));
    }

    [Fact]
    public void AMemberThatWentIsNamedAsItWas() => Assert.Equal(
        [new(new(MemberLookupKind.Field, "One"), "Plain.One was removed"), new(new(MemberLookupKind.Method, "Two"), "Plain.Two was removed"), new(new(MemberLookupKind.Property, "Three"), "Plain.Three was removed")],
        Read(new() { Removed = [Removed(0x04000009, "One"), Removed(0x06000009, "Two"), Removed(0x17000009, "Three"), Removed(0x14000009, "Four")] }));

    [Fact]
    public void ATypeThatComesOrGoesTellsOnlyOfItself()
    {
        Assert.Equal([new(new(MemberLookupKind.Type, "Plain"), "Plain is new")], Read(new() { Added = [Type, Field, Method, Property] }));
        Assert.Equal([new(new(MemberLookupKind.Type, "Lost"), "Lost was removed")], Read(new() { Removed = [new(Gone, "Lost", Gone, "Lost"), new(0x04000009, "One", Gone, "Lost")] }));
    }

    // A member's own are asked by nothing.
    [Fact]
    public void ATypeThatIsAnnotatedAnewIsNamed() => Assert.Equal([new(new(MemberLookupKind.Annotations, "Plain"), "the annotations of Plain moved")],
        Read(new() { Reannotated = [Type, Field, Method, Property] }));

    [Fact]
    public void AnAssemblysFirstOrLastExtensionMethodIsNamedByTheAssembly() =>
        Assert.Equal([new(new(MemberLookupKind.ExtensionMark, "App"), "App got its first extension method or lost its last")], Read(new() { IsExtensionMarkMoved = true }));

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new ChangedMemberReader();

        Assert.Throws<ArgumentNullException>("request", () => reader.Read(null!, EditedMethodFixtures.Metadata()).ToArray());
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!).ToArray());
    }

    private int Type => _program.Metadata.Types.Single(static type => type.Name == "Plain" && type.Key.Assembly.Name == "App").Key.MetadataToken;

    private int Field => _program.Field("Old").Key.MetadataToken;

    private int Method => _program.Metadata.Methods.Single(static method => method.Key.Assembly.Name == "App" && method.Name == "Later").Key.MetadataToken;

    private int Property => _program.Metadata.Assemblies.Single(static assembly => assembly.Identity.Name == "App").Properties.Keys.Single();

    private static int Event => 0x14000001;

    private RemovedDefinition Removed(int token, string name) => new(token, name, Type, "Plain");

    private sealed class Delta
    {
        public ImmutableArray<int> Added { get; init; } = [];
        public ImmutableArray<int> Returned { get; init; } = [];
        public ImmutableArray<RemovedDefinition> Removed { get; init; } = [];
        public ImmutableArray<int> Reannotated { get; init; } = [];
        public bool IsExtensionMarkMoved { get; init; }
    }

    private ChangedMember[] Read(Delta delta) => [.. new ChangedMemberReader().Read(new(EmissionFixtures.Options, _program.Metadata, null!, StageFixtures.Inputs with
    {
        Changes = new([new("App", AssemblyInputChange.Extended, []) { Added = delta.Added, Returned = delta.Returned, Removed = delta.Removed, Reannotated = delta.Reannotated, IsExtensionMarkMoved = delta.IsExtensionMarkMoved }], 0),
    }), _program.Services)];
}
