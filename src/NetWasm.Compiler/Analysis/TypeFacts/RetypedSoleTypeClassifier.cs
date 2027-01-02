// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// The unextended classes, but none a reference of which may hold an object of another class. A sealed type stays exact: checks
// of a reference to one are decided from the declaration, whatever the field was given.
internal sealed class RetypedSoleTypeClassifier(
    ISoleRuntimeTypeClassifier unextendedClasses,
    ISoleRuntimeTypeClassifier sealedTypes,
    IRetypedReferenceClassifier retypedReferences) : ISoleRuntimeTypeClassifier
{
    private readonly ISoleRuntimeTypeClassifier _unextendedClasses =
        unextendedClasses ?? throw new ArgumentNullException(nameof(unextendedClasses));
    private readonly ISoleRuntimeTypeClassifier _sealedTypes = sealedTypes ?? throw new ArgumentNullException(nameof(sealedTypes));
    private readonly IRetypedReferenceClassifier _retypedReferences =
        retypedReferences ?? throw new ArgumentNullException(nameof(retypedReferences));

    public bool IsSole(CliTypeIdentity type) =>
        _unextendedClasses.IsSole(type) && (!_retypedReferences.MayHoldAnother(type) || _sealedTypes.IsSole(type));
}
