// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// A virtual or interface call with many targets calls one generated function per declaration that carries the dispatch,
// instead of expanding a case per receiver type at every call site: a site of IObserver<object>.OnNext with hundreds of
// implementations grew each caller, and each generic instantiation of it, by kilobytes. The shared function's targets
// are every sharing site's, so a site whose receivers are bounded dispatches through a superset of them. A site with a
// target that is a runtime intrinsic expands it in place, as it must read the caller's frame. A site whose receivers all
// run one method (the flow found them, or the method is final) calls it directly, however many there are. In a program
// a patch may add types to (DispatchCallSiteModel.OpenReceivers), a site shares however few its targets are, so that a
// patch gives every call of the declaration a new type's method by replacing the one function.
internal static class SharedVirtualDispatch
{
    public const int MinimumTargets = SharedDispatchPolicy.MinimumTargets;

    public static string Symbol(string declaration) => "virtual-dispatch:" + declaration;
}

// A shared dispatch function: the declaration it implements, and every receiver type's target.
internal sealed record SharedVirtualDispatchPlan(MethodInstanceModel Declaration, ImmutableArray<DispatchTargetModel> Targets);
