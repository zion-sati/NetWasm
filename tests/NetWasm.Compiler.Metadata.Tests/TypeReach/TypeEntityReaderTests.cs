// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Metadata.TypeReach;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.TypeReach;

public sealed class TypeEntityReaderTests
{
    [Fact]
    public void ReadsTheBaseTheInterfacesAndTheCodesTokensOnce()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CompileSource("Entities", """
            public interface IMark { }
            public abstract class Base { public static void Called() { } public abstract void Bodiless(); }
            public abstract class Holder : Base, IMark
            {
                public static string Run() { Called(); Called(); return "text"; }
            }
            """));

        var entities = Read(assembly, "Holder");

        Assert.Equal(
            ["Base", "Called", "IMark"],
            entities.Select(entity => Name(assembly.Reader, entity)).Where(static name => name != ".ctor").Order(StringComparer.Ordinal));
        Assert.DoesNotContain(Read(assembly, "IMark"), static entity => entity.IsNil);
    }

    // Native code, or an obfuscator's decoy: an opcode that is none, a truncated operand, and a token of no table.
    [Theory]
    [InlineData(new byte[] { 0x24, 0x24, 0x24, 0x24, 0x24, 0x24 })]
    [InlineData(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x28 })]
    [InlineData(new byte[] { 0x28, 0x01, 0x00, 0x00, 0xFF, 0x2A })]
    public void ABodyThatIsNoCilNamesNothing(byte[] il)
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(Patched(assets, il));

        Assert.Equal(["Object"], Read(assembly, "Holder").Select(entity => Name(assembly.Reader, entity)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeEntityReader(null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, default));
    }

    // An assembly whose Holder.Run has the IL in place of its own.
    internal static string Patched(TestAssets assets, byte[] il)
    {
        var path = assets.CompileSource("Patched", """
            public static class Other { public static void Called() { } }
            public static class Holder { public static void Run() { Other.Called(); } }
            """);
        var image = File.ReadAllBytes(path);
        int offset;
        using (var pe = new PEReader(new MemoryStream(image)))
        {
            var reader = pe.GetMetadataReader();
            var address = reader.MethodDefinitions.Select(reader.GetMethodDefinition)
                .Single(method => reader.GetString(method.Name) == "Run").RelativeVirtualAddress;
            var body = pe.GetMethodBody(address).GetILBytes()!;
            Assert.True(body.Length >= il.Length);
            offset = image.AsSpan().IndexOf(body);
        }

        // A tiny body: its header is the byte before its code, the length in the upper six bits.
        image[offset - 1] = (byte)(il.Length << 2 | 2);
        il.CopyTo(image, offset);
        File.WriteAllBytes(path, image);
        return path;
    }

    internal static IReadOnlyCollection<EntityHandle> Read(ManagedAssembly assembly, string type) =>
        Reader().Read(assembly, assembly.Reader.TypeDefinitions
            .Single(handle => assembly.Reader.GetString(assembly.Reader.GetTypeDefinition(handle).Name) == type));

    private static string Name(MetadataReader reader, EntityHandle entity) => reader.GetString(entity.Kind switch
    {
        HandleKind.TypeDefinition => reader.GetTypeDefinition((TypeDefinitionHandle)entity).Name,
        HandleKind.TypeReference => reader.GetTypeReference((TypeReferenceHandle)entity).Name,
        HandleKind.MethodDefinition => reader.GetMethodDefinition((MethodDefinitionHandle)entity).Name,
        _ => reader.GetMemberReference((MemberReferenceHandle)entity).Name,
    });

    private static TypeEntityReader Reader() => new(new RawCilInstructionReader(new RawCilBranchTargetReader()));
}
