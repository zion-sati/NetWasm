// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class StringAllocationFinderTests
{
    private static readonly EntityKey Allocation = new(Assembly, 0x06000a01);
    private static readonly EntityKey Other = new(Assembly, 0x06000a02);

    // Calls of the allocation, named by its definition or as an instance. Another intrinsic, a method that is none and
    // an instruction that is no call allocate no string here.
    [Fact]
    public void FindsTheCallsThatAllocateAString()
    {
        var finder = Assert.IsAssignableFrom<IStringAllocationFinder>(new StringAllocationFinder(new Intrinsics()));

        Assert.Equal([0, 5], finder.Find(BlockMethods.Of(
            BlockMethods.Block(0, [Call(0, Allocation), Call(1, Other), Call(2, EntryKey), I(3, CilOperation.Nop),
                I(4, CilOperation.LoadFunction, new CilOperand.Entity(Allocation))], new StructuredFallthroughExit(new(1))),
            BlockMethods.Block(1, [I(5, CilOperation.Call, new CilOperand.MethodInstance(Instance(Allocation))),
                I(6, CilOperation.Call, new CilOperand.Index(1))], new StructuredTerminalExit(I(7, CilOperation.Return))))).Order());
    }

    [Fact]
    public void NeedsItsCollaboratorAndAMethod()
    {
        Assert.Throws<ArgumentNullException>(() => new StringAllocationFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new StringAllocationFinder(new Intrinsics()).Find(null!));
    }

    private static CilInstruction Call(int offset, EntityKey method) => I(offset, CilOperation.Call, new CilOperand.Entity(method));

    private static MethodInstanceModel Instance(EntityKey method)
    {
        var definition = new MethodDefinitionModel(method, TypeKey, "FastAllocateString", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "Test", "Owner", false), [], definition.Signature);
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == Allocation ? RuntimeIntrinsic.StringAllocate : RuntimeIntrinsic.EnumEquals;
            return method == Allocation || method == Other;
        }
    }
}
