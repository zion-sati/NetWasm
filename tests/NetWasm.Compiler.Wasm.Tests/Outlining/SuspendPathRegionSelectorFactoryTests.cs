// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Outlining;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

// A module that defines the marker of an await's suspension gets a selector of the paths that start at a call of it, by
// the marker's index among the module's functions, imports counted; another module gets none.
public sealed class SuspendPathRegionSelectorFactoryTests
{
    private static readonly AssemblyIdentity Assembly = new("CoreLib");
    private static readonly EntityKey Marker = new(Assembly, 0x06000001);
    private static readonly EntityKey Other = new(Assembly, 0x06000002);
    private static readonly WasmFunctionType Type = WasmFunctionType.Create(CliValueKind.Void);

    [Fact]
    public void TheMarkersIndexCountsTheImports()
    {
        // Two imports, a generated function, a method and the marker: function 4. A path is a call of it, a constant and
        // the body's end; a call of function 3 starts none.
        var selector = Factory().Create([Function(null), Function(Other), Function(Marker)], 2);

        Assert.NotNull(selector);
        Assert.Equal([new WasmOutlineRegion(0, 1, WasmOutlineRegionKind.Tail, 1, true)], selector.Select(Calling(4)));
        Assert.Empty(selector.Select(Calling(3)));
    }

    [Fact]
    public void AModuleWithoutTheMarkerHasNoSelector() => Assert.Null(Factory().Create([Function(null), Function(Other)], 2));

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new SuspendPathRegionSelectorFactory(null!, new Markers(), new UnsignedLeb128Encoder()));
        Assert.Throws<ArgumentNullException>(() => new SuspendPathRegionSelectorFactory(new Methods(), null!, new UnsignedLeb128Encoder()));
        Assert.Throws<ArgumentNullException>(() => new SuspendPathRegionSelectorFactory(new Methods(), new Markers(), null!));
        Assert.Throws<ArgumentNullException>(() => Factory().Create(null!, 0));
    }

    private static SuspendPathRegionSelectorFactory Factory() => new(new Methods(), new Markers(), new UnsignedLeb128Encoder());

    private static WasmBody Calling(byte function) =>
        new(new("f", WasmFunctionType.Create(CliValueKind.I4), [0x00, 0x10, function, 0x41, 0x01, 0x0B]), WasmTargetLayout.Wasm32);

    private static WasmFunctionDefinition Function(EntityKey? method) => new("f", Type, [0x00, 0x0B]) { Method = method };

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, new(Assembly, 0x02000001), "M", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    }

    private sealed class Markers : ISuspendPathMarkerClassifier
    {
        public bool IsMarker(MethodDefinitionModel method) => method.Key == Marker;
    }
}
