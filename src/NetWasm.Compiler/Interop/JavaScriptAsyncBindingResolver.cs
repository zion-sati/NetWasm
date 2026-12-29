// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Interop;

internal interface IJavaScriptAsyncBindingResolver
{
    JavaScriptAsyncMethodBinding? Resolve(MethodDefinitionModel method);
}

internal sealed class JavaScriptAsyncBindingResolver(
    ITypeFinder types,
    ITypeDefinitionResolver typeDefinitions,
    ITypeIdentityResolver identities,
    IFieldRepository fields,
    IMethodRepository methodRepository,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IJavaScriptAsyncBindingResolver
{
    private const string AsyncEntryPointType = "System.Runtime.InteropServices.AsyncEntryPoint";

    private readonly ITypeFinder _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeIdentityResolver _identities = identities ??
        throw new ArgumentNullException(nameof(identities));
    private readonly IFieldRepository _fields = fields ??
        throw new ArgumentNullException(nameof(fields));
    private readonly IMethodRepository _methodRepository = methodRepository ??
        throw new ArgumentNullException(nameof(methodRepository));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ??
        throw new ArgumentNullException(nameof(symbols));

    public JavaScriptAsyncMethodBinding? Resolve(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var asyncReturn = JavaScriptAsyncSignature.Classify(
            method.Signature.ReturnSignatureType);
        if (!asyncReturn.IsAsync)
        {
            return null;
        }

        var taskBaseDefinition = _types.FindType("System.Threading.Tasks.Task", "an asynchronous JavaScript import or export");
        var taskDefinition = _types.FindType(asyncReturn.HasResult
            ? "System.Threading.Tasks.Task`1"
            : "System.Threading.Tasks.Task", "an asynchronous JavaScript import or export");
        var typeArguments = asyncReturn.ResultType is null
            ? ImmutableArray<CliTypeIdentity>.Empty
            : [asyncReturn.ResultType];
        var taskType = typeArguments.IsEmpty
            ? _identities.GetTypeIdentity(taskDefinition.Key)
            : CliTypeIdentity.GenericInstantiation(
                _identities.GetTypeIdentity(taskDefinition.Key),
                typeArguments);
        var resultMethods = taskDefinition.Methods
            .Select(_methodRepository.GetMethod)
            .ToArray();
        // The import's task runs its continuations as the event loop's queued work (Task.SetResultForJavaScriptInterop).
        var setResult = resultMethods.ContractMember(candidate =>
            candidate.Name == "SetResultForJavaScriptInterop" &&
            candidate.Signature.ParameterSignatureTypes.Length ==
                (asyncReturn.HasResult ? 1 : 0),
            taskDefinition.FullName, "SetResultForJavaScriptInterop", $"of {(asyncReturn.HasResult ? 1 : 0)} parameter(s)");
        var commonMethods = taskBaseDefinition.Methods
            .Select(_methodRepository.GetMethod)
            .ToArray();
        var setException = commonMethods.ContractMember(candidate =>
            candidate.Name == "SetExceptionForJavaScriptInterop" &&
            candidate.Signature.ParameterSignatureTypes.IsEmpty,
            taskBaseDefinition.FullName, "SetExceptionForJavaScriptInterop", "of no parameters");
        var setCanceled = commonMethods.ContractMember(candidate =>
            candidate.Name == "SetCanceledForJavaScriptInterop" &&
            candidate.Signature.ParameterSignatureTypes.IsEmpty,
            taskBaseDefinition.FullName, "SetCanceledForJavaScriptInterop", "of no parameters");
        var taskBaseType = _identities.GetTypeIdentity(taskBaseDefinition.Key);
        var statusField = ResolveField(
            taskBaseDefinition,
            taskBaseType,
            ImmutableArray<CliTypeIdentity>.Empty,
            "_status");
        var resultField = asyncReturn.HasResult
            ? ResolveField(taskDefinition, taskType, typeArguments, "_result")
            : null;
        var binding = new JavaScriptAsyncMethodBinding(
            method.Key,
            asyncReturn,
            taskType,
            Resolve(setResult, typeArguments),
            Resolve(setException, ImmutableArray<CliTypeIdentity>.Empty),
            Resolve(setCanceled, ImmutableArray<CliTypeIdentity>.Empty))
        {
            StatusField = statusField,
            ResultField = resultField,
            GetVoidResult = Resolve(commonMethods.Single(candidate =>
                candidate.Name == "GetVoidResult" &&
                candidate.Signature.ParameterSignatureTypes.IsEmpty), []),
            NotifyCompletion = Resolve(commonMethods.ContractMember(candidate =>
                candidate.Name == "NotifyJavaScriptInterop" &&
                candidate.Signature.ParameterSignatureTypes.Length == 1,
                taskBaseDefinition.FullName, "NotifyJavaScriptInterop", "of 1 parameter"), []),
        };
        if (asyncReturn.Kind != JavaScriptAsyncReturnKind.ValueTask)
        {
            return binding with { CommandEntry = ResolveCommandEntry(asyncReturn) };
        }

        var valueTaskDefinition = _typeDefinitions.ResolveTypeIdentity(
            method.Signature.ReturnSignatureType);
        var valueTaskArguments = asyncReturn.ResultType is null
            ? ImmutableArray<CliTypeIdentity>.Empty
            : [asyncReturn.ResultType];
        var asTask = valueTaskDefinition.Methods
            .Select(_methodRepository.GetMethod)
            .ContractMember(candidate => candidate.Name == "AsTask" &&
                candidate.Signature.ParameterSignatureTypes.IsEmpty,
                valueTaskDefinition.FullName, "AsTask", "of no parameters");
        return binding with
        {
            ValueTaskTaskField = ResolveField(
                valueTaskDefinition,
                method.Signature.ReturnSignatureType,
                valueTaskArguments,
                "_task"),
            ValueTaskAsTask = Resolve(asTask, valueTaskArguments),
        };
    }

    // An entry point returns Task or Task<int>; AsyncEntryPoint's Start and Callback drive its
    // event loop from a callback-lifted wasi:cli/run.
    private CommandEntryBinding? ResolveCommandEntry(JavaScriptAsyncReturn asyncReturn)
    {
        if (asyncReturn.ResultType is { } result &&
            result.CanonicalName != CliTypeIdentity.FromStackKind(CliValueKind.I4).CanonicalName)
        {
            return null;
        }

        var methods = _types.FindType(AsyncEntryPointType, "an asynchronous JavaScript import or export").Methods
            .Select(_methodRepository.GetMethod)
            .ToImmutableArray();
        MethodInstanceModel Find(string name, int parameterCount) => Resolve(
            methods.ContractMember(candidate => candidate.Name == name &&
                candidate.Signature.ParameterSignatureTypes.Length == parameterCount,
                AsyncEntryPointType, name, $"of {parameterCount} parameter(s)"),
            ImmutableArray<CliTypeIdentity>.Empty);
        return new(Find("Start", 1), Find("Callback", 3), Find("ExitCode", 0));
    }

    private MethodInstanceModel Resolve(
        MethodDefinitionModel method,
        ImmutableArray<CliTypeIdentity> typeArguments) =>
        _methodInstances.ResolveMethodInstance(
            method.Key.Assembly,
            method.Key.MetadataToken,
            _symbols.Format(method),
            0,
            new CliGenericContext(typeArguments, []));

    private FieldInstanceModel ResolveField(
        TypeDefinitionModel definition,
        CliTypeIdentity declaringType,
        ImmutableArray<CliTypeIdentity> typeArguments,
        string name)
    {
        var field = definition.Fields
            .Select(_fields.GetField)
            .ContractMember(candidate => candidate.Name == name, definition.FullName, name);
        return new(
            field,
            declaringType,
            field.SignatureType.Substitute(typeArguments));
    }
}
