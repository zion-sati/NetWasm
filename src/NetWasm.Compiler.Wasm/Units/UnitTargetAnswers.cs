// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>The fingerprints of the module target's answers that a unit's queries record.</summary>
internal static class UnitTargetAnswers
{
    public static UnitFingerprint FunctionAddress(bool found, int index)
    {
        var answer = new UnitFingerprintBuilder();
        answer.Add(found);
        answer.Add(found ? index : -1);
        return answer.Finish();
    }

    public static UnitFingerprint CallableMethods(IReadOnlyDictionary<string, MethodInstanceModel> methods)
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
        return answer.Finish();
    }

    public static UnitFingerprint DelegateTypes(IReadOnlyList<CliTypeIdentity> types)
    {
        var answer = new UnitFingerprintBuilder();
        answer.Add(types.Count);
        foreach (var type in types) answer.Add(type);
        return answer.Finish();
    }
}
