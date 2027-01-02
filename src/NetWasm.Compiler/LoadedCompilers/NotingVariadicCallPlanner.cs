// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Notes what an assembly was parsed with, so that another compile can ask the same again.</summary>
internal sealed class NotingVariadicCallPlanner(INativeVariadicCallPlanner planner) : INativeVariadicCallPlanner
{
    private readonly INativeVariadicCallPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));

    public List<AnsweredVariadicCall> Answered { get; } = [];

    public int? FixedParameters(string libraryName, string entryPoint, IReadOnlyCollection<MethodSignatureModel> declarations)
    {
        var count = _planner.FixedParameters(libraryName, entryPoint, declarations);
        Answered.Add(new(libraryName, entryPoint, declarations, count));
        return count;
    }
}
