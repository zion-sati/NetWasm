// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Only a compile whose program has a delegate lays out what one holds.
internal sealed class FirstDelegateObstacleFinder : IFirstDelegateObstacleFinder
{
    public string? Find(EditedMethods analyzed, IRuntimeObjectLayout objects, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentNullException.ThrowIfNull(metadata);
        return objects.DelegateTargetOffset < 0 && analyzed.Methods.SelectMany(static method => method.Instructions.CallSites).Select(static site => site.Target)
            .FirstOrDefault(target => metadata.TypeClassifier.IsDelegateType(target.Definition.DeclaringType)) is { } called
            ? $"{called.CanonicalName} is of a delegate, and the program has none"
            : null;
    }
}
