// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A failed loop-version test calls the method's twin where every way to it only reads and computes: what ran before it
// ran again in the twin would do the same. A store, a call other than Unsafe.Add, an allocation or a static access on
// such a way keeps the original loop beside its copy, as does a method without an instance, a twin, or protected regions;
// a bounds check's throw, which never reaches the loop, does not count.
public sealed class LoopTwinVersionFallbackTests
{
    private static readonly AssemblyIdentity Assembly = new("LoopTwinFallbackTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Test", "Owner", false);
    private static readonly MethodInstanceModel Add = Callee(0x06000001, "Add");
    private static readonly MethodInstanceModel Other = Callee(0x06000002, "Other");
    private static readonly FieldDefinitionModel Field = new(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "f", CliValueKind.I4, false);

    [Theory]
    [InlineData("reads", true)]
    [InlineData("unsafe add", true)]
    [InlineData("guarded throw", true)]
    [InlineData("store", false)]
    [InlineData("call", false)]
    [InlineData("allocation", false)]
    [InlineData("static read", false)]
    [InlineData("store after the point in a loop", false)]
    public void OnlyWaysThatReadAndComputeReachTheTests(string shape, bool free)
    {
        var body = Body(Prefix(shape));

        Assert.Equal(free, Paths().Reach(body, [Jump(body)]));
        Assert.Equal(free, !Fallback().Fallback(body, Jump(body), []).IsEmpty);
    }

    // Each point the tests run after must be reached only through free instructions: here the method's first
    // instruction is, the jump after the store is not. A method with protected regions is left alone.
    [Fact]
    public void EveryWayInMustBeFree()
    {
        var store = Body(Prefix("store"));

        Assert.True(Paths().Reach(store, [0]));
        Assert.False(Paths().Reach(store, [0, Jump(store)]));
        Assert.False(Paths().Reach(store with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] },
            [0]));
    }

    // An instance method's twin takes `this` and its parameters; the call and return report the jump's line.
    [Fact]
    public void TheFallbackPassesEveryArgumentToTheTwinAndReturnsItsResult()
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000010), new(Assembly, 0x02000001), "Scan", false,
            new MethodSignatureModel(Int32, [Int32, Int32]), 2);
        var instance = new MethodInstanceModel(definition, Owner, [], definition.Signature);
        var body = Body(Prefix("reads")) with { Method = definition, MethodInstance = instance };
        var jump = Jump(body);

        var fallback = Fallback().Fallback(body, jump, []);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.Call, CilOperation.Return],
            fallback.Select(static instruction => instruction.Operation));
        Assert.Equal([0, 1, 2], fallback.Take(3).Select(static instruction => ((CilOperand.Index)instruction.Operand).Value));
        Assert.Equal(LoopTwins.Of(instance), ((CilOperand.MethodInstance)fallback[3].Operand).Value);
        Assert.All(fallback, instruction => Assert.Equal(body.Instructions[jump].LineOffset, instruction.LineOffset));
    }

    // The twin computes again what an expression around the loop holds on the stack.
    [Fact]
    public void WhatTheStackHoldsGoesBeforeTheTwinRuns()
    {
        var body = Body(Prefix("reads"));
        var alone = Fallback().Fallback(body, Jump(body), []);

        var held = Fallback(2).Fallback(body, Jump(body), []);

        Assert.Equal([CilOperation.Pop, CilOperation.Pop, .. alone.Select(static instruction => instruction.Operation)],
            held.Select(static instruction => instruction.Operation));
        Assert.All(held, instruction => Assert.Equal(body.Instructions[Jump(body)].LineOffset, instruction.LineOffset));
        Assert.Empty(Fallback(null).Fallback(body, Jump(body), []));
    }

    [Fact]
    public void AMethodWithoutAnInstanceOrATwinKeepsItsOriginal()
    {
        var body = Body(Prefix("reads"));
        var twin = LoopTwins.Of(body.MethodInstance!);

        Assert.Empty(Fallback().Fallback(body with { MethodInstance = null }, Jump(body), []));
        Assert.Empty(Fallback().Fallback(body with { Method = twin.Definition, MethodInstance = twin }, Jump(body), []));
        Assert.Same(InFunctionLoopVersionFallback.Instance, InFunctionLoopVersionFallback.Instance);
        Assert.Empty(InFunctionLoopVersionFallback.Instance.Fallback(body, Jump(body), []));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var body = Body(Prefix("reads"));
        Assert.Throws<ArgumentNullException>(() => new LoopTwinVersionFallback(null!, new Held(0)));
        Assert.Throws<ArgumentNullException>(() => new LoopTwinVersionFallback(Paths(), null!));
        Assert.Throws<ArgumentNullException>(() => Fallback().Fallback(null!, 0, []));
        Assert.Throws<ArgumentNullException>(() => Fallback().Fallback(body, 0, null!));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeEntryPaths(null!, new Intrinsics()));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeEntryPaths(new ControlFlowGraphBuilderFactory().Create(), null!));
        Assert.Throws<ArgumentNullException>(() => Paths().Reach(null!, []));
        Assert.Throws<ArgumentNullException>(() => Paths().Reach(body, null!));
    }

    // What runs before the jump at the label "jump" (the jump into a loop), then the loop: argument 0 counts.
    private static ImmutableArray<CilInstruction> Prefix(string shape)
    {
        var code = new CilBuilder();
        switch (shape)
        {
            case "reads":
                code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 1);
                break;
            case "unsafe add":
                code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(Add)).Op(CilOperation.Pop);
                break;
            case "guarded throw":
                code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "ok")
                    .Op(CilOperation.Call, new CilOperand.MethodInstance(Other)).Op(CilOperation.LoadNull).Op(CilOperation.Throw)
                    .Label("ok");
                break;
            case "store":
                code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, new CilOperand.Entity(Field.Key));
                break;
            case "call":
                code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(Other)).Op(CilOperation.Pop);
                break;
            case "allocation":
                code.Op(CilOperation.LoadInt32, 1).Op(CilOperation.NewArray, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop);
                break;
            case "static read":
                code.Op(CilOperation.LoadStaticField, new CilOperand.Entity(Field.Key)).Op(CilOperation.Pop);
                break;
        }
        code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0).Label("jump").Branch(CilOperation.Branch, "condition")
            .Label("head");
        if (shape == "store after the point in a loop")
        {
            code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, new CilOperand.Entity(Field.Key))
                .Branch(CilOperation.Branch, "jump");
        }
        return code
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfLessThanSigned, "head")
            .Local(CilOperation.LoadLocal, 0).Return().Build();
    }

    private static int Jump(CilMethodBody body)
    {
        var index = body.Instructions.Length - 1;
        while (body.Instructions[index] is not { Operation: CilOperation.Branch }) index--;
        return index;
    }

    private static CilMethodBody Body(ImmutableArray<CilInstruction> code)
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000011), new(Assembly, 0x02000001), "Run", true,
            new MethodSignatureModel(Int32, [Int32, Int32]), 2);
        return new(definition, 4, [CliValueKind.I4, CliValueKind.I4], code)
        {
            LocalSignatureTypes = [Int32, Int32],
            MethodInstance = new(definition, Owner, [], definition.Signature),
        };
    }

    private static EffectFreeEntryPaths Paths() => new(new ControlFlowGraphBuilderFactory().Create(), new Intrinsics());

    private static LoopTwinVersionFallback Fallback(int? held = 0) => new(Paths(), new Held(held));

    private sealed class Held(int? values) : IHeldValueCounter
    {
        public int? Count(CilMethodBody body, int index) => values;
    }

    private static MethodInstanceModel Callee(int token, string name)
    {
        var signature = new MethodSignatureModel(Int32, [Int32]);
        return new(new(new(Assembly, token), new(Assembly, 0x02000002), name, true, signature, 1), Owner, [], signature);
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method.MetadataToken == 0x06000001 ? RuntimeIntrinsic.UnsafeAdd : RuntimeIntrinsic.UnsafeAs;
            return method.MetadataToken is 0x06000001 or 0x06000002;
        }
    }
}
