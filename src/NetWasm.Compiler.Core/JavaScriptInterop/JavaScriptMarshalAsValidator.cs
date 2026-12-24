// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

public sealed class JavaScriptMarshalAsValidator : IJavaScriptMarshalAsValidator
{
    private readonly IJavaScriptMarkerMismatchFinder _mismatches;

    public JavaScriptMarshalAsValidator(IJavaScriptMarkerMismatchFinder mismatches) =>
        _mismatches = mismatches ?? throw new ArgumentNullException(nameof(mismatches));

    public string? Validate(MethodSignatureModel signature, JavaScriptMarshalAs marshalAs,
        Func<CliTypeIdentity, MethodSignatureModel?> invoke)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(marshalAs);
        ArgumentNullException.ThrowIfNull(invoke);
        for (var index = 0; index < signature.ParameterSignatureTypes.Length; index++)
        {
            if (Check(signature.ParameterSignatureTypes[index], marshalAs.Parameter(index), $"parameter {index + 1}") is
                { } parameter)
                return parameter;
        }
        return Check(signature.ReturnSignatureType, marshalAs.Result, "result");

        string? Check(CliTypeIdentity type, string? marker, string position) =>
            marker is not null && _mismatches.Find(type, marker, invoke) is { } expected
                ? $"JSMarshalAs<{JavaScriptMarshalAsRules.Describe(marker)}> does not fit the {position}, which takes " +
                  JavaScriptMarshalAsRules.Describe(expected)
                : null;
    }
}
