// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

internal interface IDelegateMetadataReachability
{
    void AddDescriptors(ReachabilitySession session);
}

// The method descriptors DelegateMetadata's run-time lookups answer with, which a program carries only once it reaches
// the lookup:
// - MethodOf (Delegate.Method) maps a delegate's method ID to its target's MethodInfo, so every method a delegate can be
//   created over (an ldftn target or a target an ldvirtftn dispatches to: the callable methods) gets a descriptor, as an
//   ldtoken of it would.
// - InvokeMethodOf (DynamicInvoke on a value typed Delegate) maps a delegate's type to its Invoke, so every delegate type
//   the program allocates gets its Invoke's descriptor, which the DynamicInvoke plan then covers.
// Each expansion adds what became callable or allocated since the last, and a descriptor added here makes the closure
// run again.
internal sealed class DelegateMetadataReachability(
    IRuntimeIntrinsicRegistry intrinsics,
    IDelegateTypeRecognizer delegateTypes,
    DelegateInvokeMethods invokeMethods) : IDelegateMetadataReachability
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));
    private readonly DelegateInvokeMethods _invokeMethods = invokeMethods ??
        throw new ArgumentNullException(nameof(invokeMethods));

    public void AddDescriptors(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var methodOf = false;
        var invokeMethodOf = false;
        foreach (var method in session.State.MethodInstances.Values)
        {
            if (_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic))
            {
                methodOf |= intrinsic == RuntimeIntrinsic.DelegateMethodOf;
                invokeMethodOf |= intrinsic == RuntimeIntrinsic.DelegateInvokeMethodOf;
            }
        }
        if (methodOf)
        {
            foreach (var method in session.State.CallableMethods.Values
                         .OrderBy(method => method.CanonicalName, StringComparer.Ordinal))
            {
                session.AddMethodDescriptor(method);
            }
        }
        if (invokeMethodOf)
        {
            foreach (var type in session.State.AllocatedTypes
                         .Where(_delegateTypes.Recognize)
                         .OrderBy(type => type.CanonicalName, StringComparer.Ordinal))
            {
                if (_invokeMethods.Resolve(type) is { } invoke)
                {
                    session.AddMethodDescriptor(invoke);
                }
            }
        }
    }
}
