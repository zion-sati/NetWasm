// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Whether the program's assemblies declare any of a feature's methods. A feature whose methods no assembly declares
// cannot be used, so its CoreLib types are not looked up: a System library may leave them out.
internal interface IMethodDeclarationDetector
{
    // Whether a type with one of the full names declares a method with one of the names.
    bool Detect(ImmutableArray<TypeDefinitionModel> types, IReadOnlySet<string> owners, IReadOnlySet<string> names);
}
