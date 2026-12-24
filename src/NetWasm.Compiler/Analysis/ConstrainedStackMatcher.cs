// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ConstrainedStackMatcher : IConstrainedStackMatcher
{
    public bool Matches(MethodDefinitionModel candidate, ConstrainedCallTargetRequest request)
    {
        var signature = candidate.Signature.Substitute(request.TypeArguments, request.MethodArguments);
        return signature.ParameterTypes.SequenceEqual(request.CallSignature.ParameterTypes) &&
               signature.ReturnType == request.CallSignature.ReturnType;
    }
}
