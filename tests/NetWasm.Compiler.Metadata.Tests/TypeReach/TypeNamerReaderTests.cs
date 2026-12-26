// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.TypeReach;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.TypeReach;

public sealed class TypeNamerReaderTests
{
    [Fact]
    public void FindsEachTypeThatNamesAType()
    {
        using var assets = TestAssets.Create();
        using var lease = MetadataCompilationTestFactory.Load(assets.CompileSource("Program", """
            public class Named { public static void Use() { } }
            public static class First { public static void Run() { Named.Use(); Named.Use(); } }
            public sealed class Second : Named { }
            public static class Third { public static void Run() => First.Run(); }
            """), [assets.CoreLib]);
        var program = lease.Snapshot.Assemblies.Single(assembly => assembly.Identity == lease.Snapshot.EntryAssemblyIdentity);

        var namers = new TypeNamerReader(Entities(), Names()).Read(program);

        Assert.Equal(["First", "Second"], Of("Named"));
        Assert.Equal(["Third"], Of("First"));
        Assert.Empty(Of("Third"));

        string[] Of(string name) =>
            [.. namers[new(program.Identity, name)].Select(static type => type.FullName).Where(type => type != name).Distinct().Order(StringComparer.Ordinal)];
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeNamerReader(null!, Names()));
        Assert.Throws<ArgumentNullException>(() => new TypeNamerReader(Entities(), null!));
        Assert.Throws<ArgumentNullException>(() => new TypeNamerReader(Entities(), Names()).Read(null!));
    }

    private static TypeEntityReader Entities() => new(new RawCilInstructionReader(new RawCilBranchTargetReader()));

    private static NamedTypeReader Names() => new(new TypeDefinitionNameReader(), new TypeReferenceIdentityReader());
}
