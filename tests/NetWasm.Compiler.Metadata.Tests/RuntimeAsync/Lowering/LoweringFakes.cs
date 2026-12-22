// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

// Fakes of the collaborators the lowering's analysis actors read through.
internal sealed class FakeMethodRepository(params MethodDefinitionModel[] methods) : IMethodRepository
{
    public MethodDefinitionModel GetMethod(EntityKey key) => Array.Find(methods, method => method.Key == key)!;
}

internal sealed class FakeFields : IFieldRepository
{
    public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException(key.ToString());
}

internal sealed class FakeSymbols : ISymbolFormatter
{
    public string Format(EntityKey key) => "Sample";

    public string Format(MethodDefinitionModel method) => "Sample::" + method.Name;
}

// The methods named here cannot suspend; any other can.
internal sealed class FakeSuspensions(params string[] completing) : IRuntimeAsyncSuspensionFacts
{
    public bool CanSuspend(MethodInstanceModel method) => Array.IndexOf(completing, method.Definition.Name) < 0;
}
