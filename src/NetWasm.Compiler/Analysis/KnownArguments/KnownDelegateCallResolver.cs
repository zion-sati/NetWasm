// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The direct call that replaces a call of a known delegate's Invoke: its method, and the field of System.Delegate that
// holds the value it takes first (an instance method's this, or the reference a static method closes over), or null
// when it takes Invoke's arguments alone. For an instance method of a value type, the target is that type boxed, and
// the call takes `unbox` of it as its this: the reference into the box that delegate dispatch passes, so the method's
// writes to its this stay in the box from one call to the next, as on desktop. A method that never reads the reference it
// takes first, as most lambdas never read their this, takes null there, so the delegate need not be read.
internal readonly record struct KnownDelegateCall(
    MethodInstanceModel Method,
    EntityKey? Target,
    CliTypeIdentity? Unboxed = null,
    bool ReadsTarget = true);

internal interface IKnownDelegateCallResolver
{
    // The direct call a call of `invoke` on the delegate makes, or null when `invoke` is no delegate's Invoke, the
    // delegate's method does not bind it as dispatch binds it, or the method is not one to call in its place.
    KnownDelegateCall? Resolve(KnownDelegateObject value, MethodInstanceModel invoke);
}

// Binds the method to the Invoke the call names, as delegate dispatch does (DelegateBindingPlanner): the Invoke the call
// site names, not the delegate type's own, so a variant conversion binds as dispatch binds it. Only a method with its
// own IL that the compiler calls as written is called directly. A Nullable<T> method is declined: boxing a nullable
// boxes its value or makes null, so the target is never the declaring type boxed (C# refuses such delegates, CS1728).
// A binding that does not take the target is called with Invoke's arguments alone, as dispatch calls it: for an open
// delegate over an instance method, the first of them is its this.
internal sealed class KnownDelegateCallResolver : IKnownDelegateCallResolver
{
    private readonly IDelegateMethodClassifier _delegateMethods;
    private readonly IDelegateBindingPlanner _bindings;
    private readonly ICompilerHandledCallClassifier _handledCalls;
    private readonly INullableTypeResolver _nullables;
    private readonly IFirstArgumentReadDetector _receivers;
    private readonly Lazy<EntityKey> _target;

    public KnownDelegateCallResolver(
        IDelegateMethodClassifier delegateMethods,
        IDelegateBindingPlanner bindings,
        ICompilerHandledCallClassifier handledCalls,
        INullableTypeResolver nullables,
        IFirstArgumentReadDetector receivers,
        ITypeFinder types,
        IFieldRepository fields)
    {
        _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        _handledCalls = handledCalls ?? throw new ArgumentNullException(nameof(handledCalls));
        _nullables = nullables ?? throw new ArgumentNullException(nameof(nullables));
        _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(fields);
        _target = new(() => types.FindType("System.Delegate", "a delegate").Fields.Select(fields.GetField)
            .ContractMember(static field => field.Name == "_target", "System.Delegate", "_target").Key);
    }

    public KnownDelegateCall? Resolve(KnownDelegateObject value, MethodInstanceModel invoke)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(invoke);
        var method = value.Method;
        var definition = method.Definition;
        var unboxed = !definition.IsStatic && method.DeclaringType.IsValueType ? method.DeclaringType : null;
        if (_delegateMethods.Classify(invoke) != DelegateMethodKind.Invoke || !definition.HasBody || definition.IsRuntimeAsync ||
            unboxed is not null && _nullables.Resolve(unboxed) is not null ||
            method.DeclaringType.ContainsGenericParameters || method.MethodArguments.Any(static type => type.ContainsGenericParameters) ||
            _handledCalls.Handles(method))
        {
            return null;
        }
        return _bindings.Plan([invoke], [method]) switch
        {
            [{ PassesTarget: true }] => new(method, _target.Value, unboxed, unboxed is not null || _receivers.Reads(method)),
            [_] => new(method, null),
            _ => null,
        };
    }
}
