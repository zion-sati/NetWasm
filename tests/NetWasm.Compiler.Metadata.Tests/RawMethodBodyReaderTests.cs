// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using NetWasm.Compiler.Metadata.Tests.TypeReach;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class RawMethodBodyReaderTests
{
    [Fact]
    public void ReadsTheInstructionsOfABody()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(TypeEntityReaderTests.Patched(assets, [0x00, 0x00, 0x00, 0x00, 0x00, 0x2a]));

        Assert.Equal([OpCodes.Nop, OpCodes.Nop, OpCodes.Nop, OpCodes.Nop, OpCodes.Nop, OpCodes.Ret], Read(assembly, "Run").Select(static instruction => instruction.OpCode));
    }

    [Fact]
    public void AMethodWithoutABodyHasNone()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CompileSource("Bodiless", "public interface I { void Run(); }"));

        Assert.Empty(Read(assembly, "Run"));
    }

    // Native code, or an obfuscator's decoy.
    [Fact]
    public void ABodyThatIsNoCilHasNone()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(TypeEntityReaderTests.Patched(assets, [0x24, 0x24, 0x24, 0x24, 0x24, 0x24]));

        Assert.Empty(Read(assembly, "Run"));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("instructions", () => new RawMethodBodyReader(null!));
        Assert.Throws<ArgumentNullException>("assembly", () => new RawMethodBodyReader(RawCilReaders.Create()).Read(null!, default));
    }

    private static ImmutableArray<RawCilInstruction> Read(ManagedAssembly assembly, string name) => new RawMethodBodyReader(RawCilReaders.Create()).Read(assembly,
        assembly.Reader.MethodDefinitions.Single(method => assembly.Reader.GetString(assembly.Reader.GetMethodDefinition(method).Name) == name));
}
