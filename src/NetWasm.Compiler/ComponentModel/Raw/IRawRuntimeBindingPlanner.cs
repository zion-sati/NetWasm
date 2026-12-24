// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IRawRuntimeBindingPlanner
{
    // The validated plan of the runtime's own WIT imports: those the module observes that the runtime's world declares
    // and the application did not bind itself.
    RawValidatedBindingPlan Plan(RawValidatedBindingPlan application, string runtimeWitPath, string? runtimeWorld);
}
