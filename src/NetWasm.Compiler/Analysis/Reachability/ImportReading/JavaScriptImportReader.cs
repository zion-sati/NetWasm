// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class JavaScriptImportReader(
    IHostCallbackReader callbacks,
    IHostArrayReader arrays,
    IHostObjectReader objects,
    IBoundaryConversionCollector conversions) : IJavaScriptImportReader
{
    private readonly IHostCallbackReader _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
    private readonly IHostArrayReader _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
    private readonly IHostObjectReader _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IBoundaryConversionCollector _conversions = conversions ?? throw new ArgumentNullException(nameof(conversions));

    public ImmutableDictionary<string, MethodInstanceModel> Read(
        MethodDefinitionModel method, JavaScriptAsyncMethodBinding? asyncBinding, ReachabilityRequirements into)
    {
        if (asyncBinding is not null)
        {
            into.EnqueuedMethods.Add(asyncBinding.SetResult);
            into.EnqueuedMethods.Add(asyncBinding.SetException);
            into.EnqueuedMethods.Add(asyncBinding.SetCanceled);
            into.Exceptions.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
            // A completion whose handle names no task throws it.
            into.Exceptions.Add(new(ManagedExceptionKind.InvalidOperation, "System.InvalidOperationException"));
        }
        if (JavaScriptDirectImport.NeverFails(method)) return ImmutableDictionary<string, MethodInstanceModel>.Empty;
        _callbacks.Read(method, into);
        // A failure the host reports raises the JSException carrying the JavaScript error; one the boundary finds
        // in a result raises a plain JSException.
        into.Exceptions.Add(new(ManagedExceptionKind.JSImportFailure, "System.Runtime.InteropServices.JavaScript.JSException"));
        into.Exceptions.Add(new(ManagedExceptionKind.JSException, "System.Runtime.InteropServices.JavaScript.JSException"));
        // An async import's settled value is marshalled exactly like a synchronous result.
        var resultType = asyncBinding?.Return.ResultType ?? method.Signature.ReturnSignatureType;
        if (resultType.CanonicalName == "primitive:string")
        {
            into.Exceptions.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
        }
        _arrays.Read(resultType, into);
        _objects.Read(resultType, into);
        return _conversions.Collect(Values(method, asyncBinding, into.HostCallbacks), into.EnqueuedMethods);
    }

    // The values an import passes: its arguments leave managed code; its result, settled value and callback
    // arguments enter it, and a callback's result leaves it.
    private static IEnumerable<BoundaryValue> Values(
        MethodDefinitionModel method,
        JavaScriptAsyncMethodBinding? asyncBinding,
        IEnumerable<HostCallbackDeclaration> callbacks)
    {
        foreach (var parameter in method.Signature.ParameterSignatureTypes) yield return new(parameter, false);
        yield return new(method.Signature.ReturnSignatureType, true);
        if (asyncBinding?.Return.ResultType is { } result) yield return new(result, true);
        foreach (var invoke in callbacks.Select(callback => callback.Invoke.Signature))
        {
            foreach (var parameter in invoke.ParameterSignatureTypes) yield return new(parameter, true);
            yield return new(invoke.ReturnSignatureType, false);
        }
    }
}
