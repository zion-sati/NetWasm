// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IConstrainedSignatureMatcher
{
    // Whether a candidate's signature, with the request's type and method arguments substituted, is the signature of the call.
    bool Matches(MethodDefinitionModel candidate, ConstrainedCallTargetRequest request);

    // Whether an implementation's declaration is the request's declaration at the call's signature.
    bool Matches(MethodInstanceModel declaration, ConstrainedCallTargetRequest request);
}
