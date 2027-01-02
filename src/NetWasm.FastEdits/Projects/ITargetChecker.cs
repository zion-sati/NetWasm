// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Evaluation;

namespace NetWasm.FastEdits.Projects;

internal interface ITargetChecker
{
    /// <summary>What a target of the project does that no edit would do again, or null.</summary>
    string? Find(Project project);
}
