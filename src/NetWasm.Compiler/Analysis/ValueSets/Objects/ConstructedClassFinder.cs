// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Objects;

internal sealed class ConstructedClassFinder(
    IUnconstructedTypeFinder unconstructed,
    IBuiltWithoutILBaseTypes built,
    IConstructorBuiltClassClassifier classes) : IConstructedClassFinder
{
    private readonly IUnconstructedTypeFinder _unconstructed = unconstructed ?? throw new ArgumentNullException(nameof(unconstructed));
    private readonly IBuiltWithoutILBaseTypes _built = built ?? throw new ArgumentNullException(nameof(built));
    private readonly IConstructorBuiltClassClassifier _classes = classes ?? throw new ArgumentNullException(nameof(classes));

    public IMembership<EntityKey> Find(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return new ConstructedClasses(_unconstructed.Find(program), _built, _classes);
    }
}
