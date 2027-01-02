// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Types;

public sealed class MethodInitializationTriggerClassifierFactory : IMethodInitializationTriggerClassifierFactory
{
    public IMethodInitializationTriggerClassifier Create(ITypeRepository types, IMethodRepository methods) =>
        new MethodInitializationTriggerClassifier(types, new PreciseStaticConstructorClassifier(methods));
}
