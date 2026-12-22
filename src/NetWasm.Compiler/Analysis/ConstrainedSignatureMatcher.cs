// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ConstrainedSignatureMatcher : IConstrainedSignatureMatcher
{
    public bool Matches(MethodDefinitionModel candidate, ConstrainedCallTargetRequest request) =>
        Matches(candidate.Signature.Substitute(request.TypeArguments, request.MethodArguments), request.CallSignature);

    public bool Matches(MethodInstanceModel declaration, ConstrainedCallTargetRequest request) =>
        declaration.Definition.Key == request.Declaration.Key &&
        Matches(declaration.Signature.Substitute(request.TypeArguments, request.MethodArguments), request.CallSignature);

    private static bool Matches(MethodSignatureModel candidate, MethodSignatureModel call) =>
        candidate.ParameterSignatureTypes.SequenceEqual(call.ParameterSignatureTypes) &&
        candidate.ReturnSignatureType.Equals(call.ReturnSignatureType);
}
