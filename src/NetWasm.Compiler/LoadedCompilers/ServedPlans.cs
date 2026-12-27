// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The held plans that one compile was made with, or none where it decoded its own.</summary>
internal sealed class ServedPlans
{
    public HeldPlans? Plans { get; set; }
}
