// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// Finds a field an edit added that a compiled expression tree reads or writes, which it does at the field's place in the object.
/// Only an object of a program that starts with the field has that place.
/// </summary>
internal sealed class ExpressionAddedFieldFinder : IProgramObstacleFinder
{
    public string? Find(CompilationInputs running, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(program);
        var name = program.MemberExecution.Fields.Values.Where(static field => field.Definition.IsBesideObject)
            .Select(static field => field.Definition.Name).Min(StringComparer.Ordinal);
        return name is null ? null : $"the edit added the field {name}, which an expression tree reads or writes";
    }
}
