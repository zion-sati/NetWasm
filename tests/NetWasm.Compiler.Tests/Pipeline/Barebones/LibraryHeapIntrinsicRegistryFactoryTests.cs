// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class LibraryHeapIntrinsicRegistryFactoryTests
{
    [Fact]
    public void OnlyWhatTheLibraryWroteForItsHeapIsWithheld()
    {
        var asked = new List<object?[]>();
        var registry = StageFixtures.Silent<IRuntimeIntrinsicRegistry>();
        var alloc = Method(1, "Alloc", 0x02000001, hasBody: true);
        var fill = Method(2, "Fill", 0x02000001, hasBody: false);
        var add = Method(3, "Add", 0x02000002, hasBody: true);

        var created = new LibraryHeapIntrinsicRegistryFactory(StageFixtures.Recording<IRuntimeIntrinsicRegistryFactory>(asked, registry))
            .Create(Symbols, [alloc, fill, add], relaxedSimd: true);

        Assert.Same(registry, created);
        var arguments = Assert.Single(asked);
        Assert.Same(Symbols, arguments[0]);
        Assert.Equal([fill, add], Assert.IsAssignableFrom<IEnumerable<MethodDefinitionModel>>(arguments[1]));
        Assert.Equal(true, arguments[2]);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("intrinsics", () => new LibraryHeapIntrinsicRegistryFactory(null!));
        var factory = new LibraryHeapIntrinsicRegistryFactory(StageFixtures.Silent<IRuntimeIntrinsicRegistryFactory>());
        Assert.Throws<ArgumentNullException>("symbols", () => factory.Create(null!, [], false));
        Assert.Throws<ArgumentNullException>("methods", () => factory.Create(Symbols, null!, false));
    }

    private static readonly ISymbolFormatter Symbols = EmissionFixtures.Fake<ISymbolFormatter>((_, arguments) =>
        ((EntityKey)arguments[0]!).MetadataToken == 0x02000001
            ? "System.Runtime.InteropServices.NativeMemory"
            : "System.Runtime.CompilerServices.Unsafe");

    private static MethodDefinitionModel Method(int token, string name, int type, bool hasBody) => ValidationTestData.Method() with
    {
        Key = new(EmissionFixtures.App, token),
        DeclaringType = new(EmissionFixtures.App, type),
        Name = name,
        RelativeVirtualAddress = hasBody ? 1 : 0,
    };
}
