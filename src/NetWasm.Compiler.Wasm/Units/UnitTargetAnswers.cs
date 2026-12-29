// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>The fingerprints of the module target's answers that a unit's queries record.</summary>
internal static class UnitTargetAnswers
{
    public static UnitAnswer FunctionAddress(ProgramNumber? slot)
    {
        var answer = new UnitFingerprintBuilder();
        answer.Add(slot is not null);
        if (slot is { } number) answer.Add(number);
        return answer.Answer();
    }

    public static UnitAnswer CallableMethods(IReadOnlyDictionary<string, MethodInstanceModel> methods)
    {
        var answer = new UnitFingerprintBuilder();
        answer.Add(methods.Count);
        foreach (var (key, method) in methods.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            answer.Add(key);
            answer.Add(method.CanonicalName);
            answer.Add(method.Definition.IsStatic);
            answer.Add(method.Signature.ReturnSignatureType);
            answer.Add(method.Signature.ParameterSignatureTypes.Length);
            foreach (var parameter in method.Signature.ParameterSignatureTypes) answer.Add(parameter);
        }
        return answer.Answer();
    }

    public static UnitAnswer DelegateTypes(IReadOnlyList<CliTypeIdentity> types)
    {
        var answer = new UnitFingerprintBuilder();
        answer.Add(types.Count);
        foreach (var type in types) answer.Add(type);
        return answer.Answer();
    }

    public static void Add(ref UnitFingerprintBuilder answer, HostCallbackDeclaration callback) =>
        answer.Add(callback.Invoke.CanonicalName);

    public static void Add(ref UnitFingerprintBuilder answer, JavaScriptAsyncMethodBinding binding)
    {
        answer.Add(binding.Return.ToString());
        answer.Add(binding.TaskType);
        answer.Add(binding.SetResult.CanonicalName);
        answer.Add(binding.SetException.CanonicalName);
        answer.Add(binding.SetCanceled.CanonicalName);
        answer.Add(binding.ValueTaskTaskField);
        answer.Add(binding.ValueTaskAsTask);
        answer.Add(binding.StatusField);
        answer.Add(binding.ResultField);
        answer.Add(binding.GetVoidResult);
        answer.Add(binding.NotifyCompletion);
        answer.Add(binding.CommandEntry?.Start);
        answer.Add(binding.CommandEntry?.Callback);
        answer.Add(binding.CommandEntry?.ExitCode);
    }

    public static void Add(ref UnitFingerprintBuilder answer, ObjectArrayDelegateAdapterPlan adapter)
    {
        answer.Add(adapter.Factory.CanonicalName);
        answer.Add(adapter.DelegateType);
        answer.Add(adapter.Invoke);
        answer.Add(adapter.Target.CanonicalName);
        answer.Add(adapter.IsSupported);
    }

    // The number of runs and which are of one type decide the code; the numbers are in it.
    public static void Add(ref UnitFingerprintBuilder answer, TypeTestRuns runs)
    {
        answer.Add(runs.Matching.Length);
        foreach (var run in runs.Matching)
        {
            answer.Add(run.IsOneType);
            answer.Add(run.First);
            answer.Add(run.Last);
        }
        foreach (var shared in runs.Shared) answer.Add(shared);
    }

    // The ABI plans are records whose generated text lists their members.
    public static void Add(ref UnitFingerprintBuilder answer, NativeMethodImport import)
    {
        answer.Add(import.Method.CanonicalName);
        answer.Add(import.Import);
        answer.Add(import.Abi.ToString());
    }

    public static void Add(ref UnitFingerprintBuilder answer, NativeCallbackMethodPlan callback)
    {
        answer.Add(callback.Method.CanonicalName);
        answer.Add(callback.Abi.ToString());
        answer.Add(callback.NativeSymbol);
        answer.Add(callback.RuntimeImportSymbol);
        answer.Add(callback.ThunkExportName);
        answer.Add(callback.GetterName);
        answer.Add(callback.GetterIndex is not null);
    }

    public static UnitAnswer MemberExecution(MemberExecutionPlan members)
    {
        var answer = new UnitFingerprintBuilder();
        answer.Add(members.Methods.Count);
        foreach (var (key, plan) in members.Methods.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            answer.Add(key);
            answer.Add(plan.Descriptor.CanonicalName);
            answer.Add(plan.Callee.CanonicalName);
            answer.Add(plan.RequiresDispatch);
            answer.Add(plan.Targets.Length);
            foreach (var dispatch in plan.Targets)
            {
                answer.Add(dispatch.ReceiverType);
                answer.Add(dispatch.Method.CanonicalName);
            }
        }
        answer.Add(members.Fields.Count);
        foreach (var (key, field) in members.Fields.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            answer.Add(key);
            answer.Add(field.CanonicalName);
        }
        answer.Add(members.UnsupportedTarget);
        answer.Add(members.DelegateInvocation is not null);
        if (members.DelegateInvocation is { } invocation)
        {
            answer.Add(invocation.Methods.Count);
            foreach (var (key, method) in invocation.Methods.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                answer.Add(key);
                answer.Add(method.CanonicalName);
            }
            answer.Add(invocation.UnsupportedTarget.CanonicalName);
            answer.Add(invocation.ArgumentTarget.CanonicalName);
            answer.Add(invocation.ParameterCountTarget.CanonicalName);
            answer.Add(invocation.InvocationTarget.CanonicalName);
        }
        return answer.Answer();
    }
}
