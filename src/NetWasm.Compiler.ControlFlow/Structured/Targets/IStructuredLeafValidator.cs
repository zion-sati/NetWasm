// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal interface IStructuredLeafValidator
{
    // What a region without bodies may name from where it stands.
    void Validate(StructuredRegion region, StructuredMethod method, StructuredValidationScope scope);
}
