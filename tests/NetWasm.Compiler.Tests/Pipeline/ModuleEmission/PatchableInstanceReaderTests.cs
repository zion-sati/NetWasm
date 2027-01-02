// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class PatchableInstanceReaderTests
{
    private static readonly MethodInstanceModel First = Instantiation(0x06000001);
    private static readonly MethodInstanceModel Second = Instantiation(0x06000002);

    [Fact]
    public void TheInstantiationsOfAPatchableAssemblysMethodsAreReadInOneOrder()
    {
        var instances = new PatchableInstanceReader().Read(Reached(Second, First), new HashSet<string> { App.Name });

        Assert.Equal([First.Definition.Key, Second.Definition.Key], instances.Select(static instance => instance.Definition));
        Assert.Equal(UnitMethodInstanceCodec.Encode(First).Encoding, instances[0].Encoding);
    }

    [Theory]
    [InlineData("Library")]
    [InlineData(null)]
    public void AnotherAssemblysAreNot(string? patchable) => Assert.Empty(new PatchableInstanceReader().Read(Reached(First),
        patchable is null ? new HashSet<string>() : new HashSet<string> { patchable }));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("program", () => new PatchableInstanceReader().Read(null!, new HashSet<string>()));
        Assert.Throws<ArgumentNullException>("assemblies", () => new PatchableInstanceReader().Read(ValidationTestData.Program(), null!));
    }

    private static ReachableProgram Reached(params MethodInstanceModel[] methods) => ValidationTestData.Program() with
    {
        ConstructedMethods = methods.ToDictionary(static method => method.CanonicalName,
            static method => EditedMethodFixtures.Analysis(method).Body).ToProgramDictionary(),
    };
}
