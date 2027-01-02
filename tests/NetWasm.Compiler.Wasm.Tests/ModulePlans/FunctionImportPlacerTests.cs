// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class FunctionImportPlacerTests
{
    // From index 100: two JSImports, two WIT functions that three methods declare, one native symbol that two methods
    // share, one addressed callback's getter, and one trampoline.
    [Fact]
    public void TheImportsFollowEachOther()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var wit = Definition(0x06000062) with { WitImport = new("example:host/api@1.0.0", "read") };
        var callback = Instance(0x06000080);
        var request = Request() with
        {
            JSImportMethods = [Definition(0x06000060), Definition(0x06000061)],
            WitImportMethods =
            [
                wit, wit with { Key = Key(0x06000063), WitImport = new("example:host/api@1.0.0", "write") }, wit with { Key = Key(0x06000064) },
            ],
            NativeCallbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(callback.CanonicalName, callback),
            Methods = ImmutableDictionary<EntityKey, ControlFlow.Structured.StructuredMethod>.Empty.Add(EntryKey, Body(Definition(0x06000001, "Direct"), null,
                I(0, CilOperation.CallIndirect, new CilOperand.CallSite(signature, Unmanaged: false)),
                I(5, CilOperation.CallIndirect, new CilOperand.CallSite(signature, Unmanaged: true)))),
            ConstructedMethods = ImmutableDictionary<string, ControlFlow.Structured.StructuredMethod>.Empty.Add("constructed",
                Body(Definition(0x06000090), Instance(0x06000090, Generic), I(7, CilOperation.CallIndirect, new CilOperand.CallSite(signature, Unmanaged: true)))),
        };
        var plans = new Plans(callback);

        var plan = new FunctionImportPlacer(plans, plans, plans).Place(request, 100);

        Assert.Equal(
        [
            (0x06000060, 100), (0x06000061, 101), (0x06000062, 102), (0x06000063, 103), (0x06000064, 102), (0x06000070, 104), (0x06000071, 104),
        ], plan.Methods.Select(static item => (item.Key.MetadataToken, item.Value.Value)).Order());
        Assert.Equal(105, plans.FirstGetter);
        Assert.Equal(106, plans.FirstTrampoline);
        Assert.Equal(107, plan.EndIndex);
        Assert.Equal([new(signature, "Direct", 5), new(signature, Instance(0x06000090, Generic).CanonicalName, 7)], plans.Uses);
        Assert.Same(plans.Trampolines, plan.NativeImports.CallSites);
        Assert.Same(plans.Callbacks, plan.NativeCallbacks);
    }

    [Fact]
    public void WithoutCallbacksNoneArePlanned()
    {
        var plans = new Plans(Instance(0x06000080));

        var plan = new FunctionImportPlacer(plans, plans, plans).Place(Request(), 7);

        Assert.Same(NativeCallbackPlan.Empty, plan.NativeCallbacks);
        Assert.Null(plans.FirstGetter);
        Assert.Equal(8, plans.FirstTrampoline);
    }

    [Fact]
    public void NeedsARequest()
    {
        var plans = new Plans(Instance(0x06000080));
        Assert.Throws<ArgumentNullException>(() => new FunctionImportPlacer(plans, plans, plans).Place(null!, 0));
    }

    // Two methods of one native symbol, one addressed callback, and one trampoline.
    private sealed class Plans(MethodInstanceModel callback) : INativeImportPlanner, INativeCallbackPlanBuilder, INativeCallSitePlanner
    {
        public int? FirstGetter { get; private set; }
        public int? FirstTrampoline { get; private set; }
        public ImmutableArray<NativeCallSiteUse> Uses { get; private set; } = [];
        public NativeCallbackPlan? Callbacks { get; private set; }
        public NativeCallSitePlan? Trampolines { get; private set; }

        public NativeImportPlan Plan(IEnumerable<MethodInstanceModel> methods)
        {
            var import = new WasmFunctionImport("env", "read", new([], CliValueKind.Void));
            var signature = MethodSignatureModel.Create(CliValueKind.Void);
            var abi = NativeAbiTestSupport.Plan(
                new("env", "read", System.Reflection.MethodImportAttributes.CallingConventionCDecl, false, false, null), signature, signature);
            return new([new(Instance(0x06000070), abi, import), new(Instance(0x06000071), abi, import)]);
        }

        public NativeCallbackPlan Build(
            IReadOnlyDictionary<string, MethodInstanceModel> callbacks, IReadOnlySet<string> addressedCallbacks, int firstGetterIndex)
        {
            Assert.Equal([callback], callbacks.Values);
            FirstGetter = firstGetterIndex;
            return Callbacks = new([new(callback, null!, "symbol", "import", "thunk", "getter", new(firstGetterIndex))]);
        }

        public NativeCallSitePlan Plan(IEnumerable<NativeCallSiteUse> uses, NativeCallbackPlan callbacks, int firstImportIndex)
        {
            Assert.Same(Callbacks ?? NativeCallbackPlan.Empty, callbacks);
            Uses = [.. uses];
            FirstTrampoline = firstImportIndex;
            return Trampolines = new([new("trampoline", new([], CliValueKind.Void), new(firstImportIndex))], ImmutableDictionary<string, NativeCallSiteLowering>.Empty);
        }
    }
}
