// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Planning;

public sealed class FunctionIndexRelocatorTests
{
    private static readonly EntityKey Method = new(new("App"), 0x06000001);
    // Where each index of the module goes: 100 after it.
    private static readonly ImmutableDictionary<int, int> Moves = Enumerable.Range(0, 40).ToImmutableDictionary(static index => index, static index => index + 100);

    [Fact]
    public void EveryIndexThePlansHoldMoves()
    {
        var target = EmitterTestSupport.CreateInstructionModuleTarget() with
        {
            FunctionIndices = new(Direct(1), Named(2), Named(3), Direct(4))
            {
                ManagedThrowFunctionIndex = OptionalFunctionIndex.At(5),
                ManagedRethrowFunctionIndex = OptionalFunctionIndex.At(6),
                FirstRuledOutThrow = OptionalFunctionIndex.At(7),
                DelegateMulticastHelpers = Named(8),
                JSImportForwarders = Direct(9),
                DelegateInvokeMethods = Direct(10),
                ConstructedDelegateInvokeMethods = Named(11),
                SharedVirtualDispatches = Named(12),
            },
            ModuleData = ModuleDataPlan.Empty with
            {
                StaticInitializerGuards = new Dictionary<string, StaticInitializerGuard>
                {
                    ["own"] = new(64, Method, null) { FunctionIndex = OptionalFunctionIndex.At(13) },
                    ["inline"] = new(68, Method, null),
                },
                StaticInitializerFunctions = new([new("own", 13, 14, 64)], new(72, 15)),
            },
        };

        var moved = new FunctionIndexRelocator().Relocate(target, Moves);

        var (map, data) = (moved.FunctionIndices, moved.ModuleData);
        Assert.Equal([101, 104, 109, 110], new[] { map.DirectMethods, map.ImportedMethods, map.JSImportForwarders, map.DelegateInvokeMethods }
            .Select(static indices => indices[Method].Value));
        Assert.Equal([102, 103, 108, 111, 112], new[] { map.ConstructedMethods, map.DelegateInvokeHelpers, map.DelegateMulticastHelpers,
            map.ConstructedDelegateInvokeMethods, map.SharedVirtualDispatches }.Select(static indices => indices["name"].Value));
        Assert.Equal((105, 106, 107), (map.ManagedThrowFunctionIndex.Value, map.ManagedRethrowFunctionIndex.Value, map.FirstRuledOutThrow.Value));
        Assert.Equal(new(64, Method, null) { FunctionIndex = OptionalFunctionIndex.At(113) }, data.StaticInitializerGuards["own"]);
        Assert.False(data.StaticInitializerGuards["inline"].FunctionIndex.IsPresent);
        Assert.Equal([new("own", 113, 114, 64)], data.StaticInitializerFunctions!.Initializers);
        Assert.Equal(new(72, 115), data.StaticInitializerFunctions.Failure);
    }

    // A program without exceptions or static initializers of its own has nothing there to move.
    [Fact]
    public void WhatAModuleLacksStaysAbsent()
    {
        var target = EmitterTestSupport.CreateInstructionModuleTarget();
        var relocator = new FunctionIndexRelocator();

        var moved = relocator.Relocate(target, Moves);
        var caught = relocator.Relocate(target with
        {
            ModuleData = ModuleDataPlan.Empty with { StaticInitializerFunctions = new([], null) },
        }, Moves);

        Assert.False(moved.FunctionIndices.ManagedThrowFunctionIndex.IsPresent);
        Assert.Null(moved.ModuleData.StaticInitializerFunctions);
        Assert.Null(caught.ModuleData.StaticInitializerFunctions!.Failure);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("target", () => new FunctionIndexRelocator().Relocate(null!, Moves));
        Assert.Throws<ArgumentNullException>("functions", () => new FunctionIndexRelocator().Relocate(EmitterTestSupport.CreateInstructionModuleTarget(), null!));
    }

    private static ImmutableDictionary<EntityKey, WasmFunctionIndex> Direct(int index) =>
        ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(Method, new(index));

    private static ImmutableDictionary<string, WasmFunctionIndex> Named(int index) =>
        ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("name", new(index));
}
