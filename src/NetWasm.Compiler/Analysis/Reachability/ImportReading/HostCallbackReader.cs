// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class HostCallbackReader(
    IDelegateTypeRecognizer delegateTypes,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    ITypeFinder typeFinder,
    IHostObjectReader objects,
    IHostArrayReader arrays) : IHostCallbackReader
{
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ?? throw new ArgumentNullException(nameof(delegateTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly IHostObjectReader _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IHostArrayReader _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public void Read(MethodDefinitionModel method, ReachabilityRequirements into)
    {
        for (var parameterIndex = 0;
             parameterIndex < method.Signature.ParameterSignatureTypes.Length;
             parameterIndex++)
        {
            var parameter = method.Signature.ParameterSignatureTypes[parameterIndex];
            if (!_delegateTypes.Recognize(parameter))
            {
                continue;
            }
            var delegateType = _typeDefinitions.ResolveTypeIdentity(parameter);
            var invoke = delegateType.Methods
                .Select(_methods.GetMethod)
                .Single(candidate => candidate.Name == "Invoke");
            var invokeSignature = invoke.Signature.Substitute(
                parameter.Shape == CliTypeShape.GenericInstantiation
                    ? parameter.TypeArguments
                    : []);
            into.Types.Add(delegateType.Key);
            into.HostCallbacks.Add(new(
                method.Key,
                parameterIndex,
                new MethodInstanceModel(invoke, parameter, [], invokeSignature),
                $"netwasm.callback.{method.Key.MetadataToken:x8}.{parameterIndex}"));
            foreach (var callbackParameter in invokeSignature.ParameterSignatureTypes)
            {
                if (callbackParameter.CanonicalName == "primitive:string")
                {
                    into.Types.Add(_typeFinder.FindType("System.String").Key);
                    into.Exceptions.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
                }
                // The callback wrapper wraps a JSObject argument without a CIL newobj.
                _objects.Read(callbackParameter, into);
                _arrays.Read(callbackParameter, into);
            }
        }
    }
}
