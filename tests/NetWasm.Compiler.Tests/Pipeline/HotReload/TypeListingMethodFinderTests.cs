// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class TypeListingMethodFinderTests
{
    private static readonly MethodSignatureModel Signature = MethodSignatureModel.Create(CliValueKind.Void);
    private static readonly MethodDefinitionModel Clone = Method(7);
    private static readonly MethodDefinitionModel Length = Method(8);
    private static readonly CilOperand Number = new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4));

    // Plain and constructed methods that load a virtual function, call through a pointer or call an intrinsic with a list. A
    // cast, an unboxed number, a call of another method and an intrinsic without a list have none.
    [Fact]
    public void FindsTheMethodsThatHoldAListOfTypes()
    {
        var clones = Body(CilOperation.Call, new CilOperand.Entity(Clone.Key), 2);
        var program = ValidationTestData.Program() with
        {
            Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(clones.Method.Definition.Key, clones)
                .Add(Method(4).Key, Body(CilOperation.CastClass, Number, 4)).ToProgramDictionary(),
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("unboxes", Body(CilOperation.Unbox, Number, 5)).Add("unboxes a copy", Body(CilOperation.UnboxAny, Number, 5))
                .Add("clones", Body(CilOperation.Call, new CilOperand.Entity(Clone.Key), 3))
                .Add("clones virtually", Body(CilOperation.CallVirtual, new CilOperand.MethodInstance(new(Clone, CliTypeIdentity.Named(new("Library"), "System", "DelegateRuntime", isValueType: false), [], Signature)), 3))
                .Add("calls through a pointer", Body(CilOperation.CallIndirect, new CilOperand.CallSite(Signature), 6))
                .Add("loads a virtual function", Body(CilOperation.LoadVirtualFunction, new CilOperand.Entity(Length.Key), 6))
                .Add("measures", Body(CilOperation.Call, new CilOperand.Entity(Length.Key), 6))
                .Add("calls", Body(CilOperation.Call, new CilOperand.Entity(Method(9).Key), 6))
                .Add("takes its address", Body(CilOperation.LoadFunction, new CilOperand.Entity(Clone.Key), 6)).ToProgramDictionary(),
        };

        Assert.Equal(new[] { clones.Method.CanonicalName, "calls through a pointer", "clones", "clones virtually", "loads a virtual function" }.Order(StringComparer.Ordinal),
            new TypeListingMethodFinder().Find(program, new Intrinsics()).Order(StringComparer.Ordinal));
        Assert.Throws<ArgumentNullException>("program", static () => { new TypeListingMethodFinder().Find(null!, new Intrinsics()); });
        Assert.Throws<ArgumentNullException>("intrinsics", () => { new TypeListingMethodFinder().Find(program, null!); });
    }

    private static MethodDefinitionModel Method(int token) =>
        new(new(new("Library"), 0x06000000 | token), new(new("Library"), 0x02000001), "Run", true, Signature, 1);

    private static ManagedMethodBody Body(CilOperation operation, CilOperand operand, int token) => ValidationTestData.ManagedMethodBody(
        [new(0, 1, operation, operand), new(1, 1, CilOperation.Return, new CilOperand.None())], Method(token));

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == Clone.Key ? RuntimeIntrinsic.DelegateClone : RuntimeIntrinsic.StringLength;
            return method == Clone.Key || method == Length.Key;
        }
    }
}
