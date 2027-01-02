// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Objects;

// Not a class an object of which is made without a constructor, nor one that is the base of a type the compiler or runtime builds.
internal sealed class ConstructedClasses(
    IReadOnlySet<EntityKey> unconstructed,
    IBuiltWithoutILBaseTypes built,
    IConstructorBuiltClassClassifier classes) : IMembership<EntityKey>
{
    private readonly IReadOnlySet<EntityKey> _unconstructed = unconstructed ?? throw new ArgumentNullException(nameof(unconstructed));
    private readonly IBuiltWithoutILBaseTypes _built = built ?? throw new ArgumentNullException(nameof(built));
    private readonly IConstructorBuiltClassClassifier _classes = classes ?? throw new ArgumentNullException(nameof(classes));

    public bool Contains(EntityKey item) => !_unconstructed.Contains(item) && !_built.Contains(item) && _classes.Classify(item);
}
