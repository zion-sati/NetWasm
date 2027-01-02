// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.StaticData;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class DescriptorReserverTests
{
    private readonly ManagedStaticDataBuildState _state = new() { Space = new(101) };
    private readonly Dictionary<string, int> _addresses = new(StringComparer.Ordinal);

    [Fact]
    public void EachObjectTakesTheNextAlignedPlace()
    {
        var layout = new ObjectLayout(5, 10, []);
        var reserver = Reserver(DescriptorShapes.Layouts() with
        {
            Objects = ImmutableDictionary<EntityKey, ObjectLayout>.Empty.Add(DescriptorShapes.DescriptorType.Key, layout),
        });

        var first = reserver.Reserve("one", DescriptorShapes.DescriptorType, StaticDataKind.MethodDescriptor, _addresses, "first");
        var second = reserver.Reserve("two", DescriptorShapes.DescriptorType, StaticDataKind.MethodDescriptor, _addresses, "second");

        Assert.Equal(new DescriptorReservation<string>("one", DescriptorShapes.DescriptorType, layout, 104), first);
        Assert.Equal(new DescriptorReservation<string>("two", DescriptorShapes.DescriptorType, layout, 116), second);
        Assert.Equal(126, _state.Space.Next);
        Assert.Equal(new Dictionary<string, int> { ["first"] = 104, ["second"] = 116 }, _addresses);
    }

    [Fact]
    public void ADescriptorTypeWithoutALayoutFails() =>
        Assert.Equal(
            $"object layout for '{DescriptorShapes.DescriptorType.Key}' was not generated",
            DescriptorShapes.Fails(() => Reserver(DescriptorShapes.Layouts()).Reserve("one", DescriptorShapes.DescriptorType, StaticDataKind.MethodDescriptor, _addresses, "first")));

    [Fact]
    public void ArgumentsAreRequired()
    {
        var reserver = Reserver(DescriptorShapes.Layouts());

        Assert.Throws<ArgumentNullException>(() => reserver.Reserve("one", null!, StaticDataKind.MethodDescriptor, _addresses, "first"));
        Assert.Throws<ArgumentNullException>(() => reserver.Reserve("one", DescriptorShapes.DescriptorType, StaticDataKind.MethodDescriptor, null!, "first"));
    }

    private DescriptorReserver Reserver(ManagedTypeLayouts types) => new(types, WasmTargetLayout.Wasm32, new StaticDataAllocator(_state.Space));
}
