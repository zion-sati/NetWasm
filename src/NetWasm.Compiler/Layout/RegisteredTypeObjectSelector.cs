// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

// Every type the runtime knows, for a program that takes edits: an edit may name one whose object the runtime has already made
// for a GetType. A program without System.Type has no such object.
internal sealed class RegisteredTypeObjectSelector(
    ITypeFinder typeFinder,
    ManagedTypeLayouts types,
    ManagedStaticDataBuildState state) : ITypeObjectSelector
{
    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly ManagedTypeLayouts _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public IReadOnlyCollection<TypeObjectSubject> Select() =>
        _types.Objects.ContainsKey(_typeFinder.FindType(RuntimeTypeObjects.ClassName, "typeof or GetType").Key)
            ? [.. _state.PendingTypeFacts.Select(static type => new TypeObjectSubject(type.Identity.CanonicalName, type.TypeId))]
            : [];
}
