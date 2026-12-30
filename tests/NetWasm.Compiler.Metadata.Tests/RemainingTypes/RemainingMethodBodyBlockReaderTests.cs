// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RemainingTypes;

namespace NetWasm.Compiler.Metadata.Tests.RemainingTypes;

public sealed class RemainingMethodBodyBlockReaderTests
{
    private static readonly PEReader File = (PEReader)RuntimeHelpers.GetUninitializedObject(typeof(PEReader));

    // Its place in the assembly's file is that of other code.
    [Fact]
    public void TheCodeOfAMethodWhoseTypeIsGoneIsNotRead()
    {
        var bodies = new Bodies();
        var reader = new RemainingMethodBodyBlockReader(bodies, new HashSet<EntityKey> { MetadataActorTestData.Method.DeclaringType }, new Symbols());

        var gone = Assert.Throws<RemainingMethodCodeException>(() => reader.Read(File, MetadataActorTestData.Method));

        Assert.Equal("Sample::Run was removed, and the edit needs its code", gone.Message);
        Assert.Empty(bodies.Read);
    }

    [Fact]
    public void AnyOtherIs()
    {
        var bodies = new Bodies();

        Assert.Null(new RemainingMethodBodyBlockReader(bodies, new HashSet<EntityKey>(), new Symbols()).Read(File, MetadataActorTestData.Method));

        Assert.Equal([(File, MetadataActorTestData.Method)], bodies.Read);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var none = new HashSet<EntityKey>();
        Assert.Throws<ArgumentNullException>("bodies", () => new RemainingMethodBodyBlockReader(null!, none, new Symbols()));
        Assert.Throws<ArgumentNullException>("remaining", () => new RemainingMethodBodyBlockReader(new Bodies(), null!, new Symbols()));
        Assert.Throws<ArgumentNullException>("symbols", () => new RemainingMethodBodyBlockReader(new Bodies(), none, null!));
        Assert.Throws<ArgumentNullException>("method", () => new RemainingMethodBodyBlockReader(new Bodies(), none, new Symbols()).Read(File, null!));
    }

    private sealed class Bodies : IMetadataMethodBodyBlockReader
    {
        public List<(PEReader, MethodDefinitionModel)> Read { get; } = [];

        MethodBodyBlock IMetadataMethodBodyBlockReader.Read(PEReader source, MethodDefinitionModel method)
        {
            Read.Add((source, method));
            return null!;
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => "Sample";

        public string Format(MethodDefinitionModel method) => "Sample::Run";
    }
}
