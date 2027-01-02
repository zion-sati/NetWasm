// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Composes the planner of one type from the planners of its fields' kinds.
internal static class NativeStructTypePlannerFactory
{
    public static INativeStructTypePlanner Create(INativeStructSource structs, IMetadataIdentityBaseTypeResolver baseTypes) =>
        new NativeStructTypePlanner(structs, new NativeStructFieldsPlanner(
            new NativeBaseLayoutPlanner(structs, baseTypes),
            new NativeFieldPlanner(structs, new NativeReferenceFieldPlanner(
                new NativeStringFieldPlanner(), new NativeArrayFieldPlanner(structs), new NativeClassFieldPlanner(structs, baseTypes)),
                new NativeStubReferenceFieldPlanner(new NativeStringFieldPlanner(), new NativeDelegateFieldPlanner(structs))),
            new SingleNativeScalarFinder()));
}
