// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedDelegateJoiner : IAppendedDelegateJoiner
{
    public UnitPlans Join(UnitPlans plans, ImmutableArray<AppendedDelegate> delegates)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (delegates.IsEmpty) return plans;
        var functions = plans.Target.FunctionIndices;
        var constructed = delegates.ToLookup(static added => added.Invoke.Constructed is not null);
        return plans with
        {
            Target = plans.Target with
            {
                FunctionIndices = functions with
                {
                    DelegateInvokeHelpers = functions.DelegateInvokeHelpers.AddRange(delegates.Select(static added => KeyValuePair.Create(added.Type, new WasmFunctionIndex(added.Function)))),
                    DelegateMulticastHelpers = functions.DelegateMulticastHelpers.AddRange(delegates.Select(static added => KeyValuePair.Create(added.Type, new WasmFunctionIndex(added.Multicast)))),
                    DelegateInvokeMethods = functions.DelegateInvokeMethods.AddRange(constructed[false].Select(static added => KeyValuePair.Create(added.Invoke.Definition, new WasmFunctionIndex(added.Function)))),
                    ConstructedDelegateInvokeMethods = functions.ConstructedDelegateInvokeMethods.AddRange(
                        constructed[true].Select(static added => KeyValuePair.Create(added.Invoke.Constructed!, new WasmFunctionIndex(added.Function)))),
                },
            },
        };
    }
}
