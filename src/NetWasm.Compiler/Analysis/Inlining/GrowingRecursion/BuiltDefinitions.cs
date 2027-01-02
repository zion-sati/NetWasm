// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;

// The generic types and methods that a method's own code instantiates with a type built around one of the method's type
// parameters: Node<Left<T>> in Node<T>.Depth, by the definition of Node. And the methods it hands a parameter to, as it is
// or built around, whose code goes on from there.
internal sealed record BuiltDefinitions(
    IReadOnlySet<CliTypeIdentity> Types, IReadOnlySet<EntityKey> Methods, IReadOnlyCollection<MethodInstanceModel> Callees)
{
    public bool Contains(MethodInstanceModel method) =>
        Methods.Contains(method.Definition.Key) || method.DeclaringType.ElementType is { } type && Types.Contains(type);
}
