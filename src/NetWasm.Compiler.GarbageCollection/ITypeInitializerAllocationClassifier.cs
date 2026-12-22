// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// Tells whether the type initializer an access or call may run can collect.
public interface ITypeInitializerAllocationClassifier
{
    bool IsAllocating(
        EntityKey typeDefinition,
        CliTypeIdentity? declaringType,
        IMembership<EntityKey> allocatingMethods,
        IMembership<string> allocatingConstructedMethods);
}
