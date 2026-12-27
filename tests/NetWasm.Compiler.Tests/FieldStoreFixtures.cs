// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The field store passes' real parts over a test's own types and fields.
internal static class FieldStoreFixtures
{
    public static FieldContainers Containers(ITypeRepository types, IFieldRepository fields) =>
        new(new FieldDeclaringTypeReader(types, fields), new SlotDeclaredTypeReader(new ArgumentTypeReader()));

    public static FieldStorePlaceFinder Places(ITypeRepository types, IFieldRepository fields) =>
        new(new FieldDeclaringTypeReader(types, fields), new AddressedTypeReader(fields, new SlotDeclaredTypeReader(new ArgumentTypeReader())),
            new NonFallthroughEntryFinder(),
            new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(new NoCalls()))));

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
