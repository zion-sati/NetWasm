// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Composes the kinds of argument and result in the order they are asked: a kind may leave a type for a later one.
internal static class NativeMarshallingClassifierFactory
{
    public static NativeMarshallingClassifier Create(
        ITypeDefinitionResolver definitions,
        IBaseTypeIdentityResolver baseTypes,
        IMethodRepository methods,
        INativeBlittableTypeClassifier blittable,
        NativeMarshallingMembers members,
        INativeArrayMethodResolver arrays,
        INativeStringBuilderMethodResolver stringBuilders,
        INativeStructCopierFactory copiers,
        INativeDelegateTypeFinder delegates,
        INativeCallbackFinder callbacks)
    {
        var structs = new NativeStructCopierResolver(copiers, members);
        var scalars = new NativeScalarFormResolver();
        var strings = new NativeStringFormResolver();
        var handles = new NativeHandleKindFinder(baseTypes);
        var constructors = new NativeHandleConstructorResolver(definitions, methods);
        var called = new NativeCallbackValidator(callbacks);
        return new(
            [
                new StructArgumentPlanner(structs),
                new ByReferenceScalarArgumentPlanner(scalars, members),
                new ScalarArgumentPlanner(scalars, members),
                new StringArgumentPlanner(strings, members),
                new ByReferenceStringArgumentPlanner(strings, members),
                new StringBuilderArgumentPlanner(stringBuilders, members),
                new PrimitiveArgumentPlanner(),
                new ByReferenceDelegateArgumentPlanner(delegates, called, members),
                new ByReferenceHandleArgumentPlanner(handles, constructors, members),
                new ArrayArgumentPlanner(
                [
                    new Utf16ArrayArgumentPlanner(members),
                    new ConvertedArrayArgumentPlanner(arrays),
                    new BlittableArrayArgumentPlanner(blittable, members),
                    new StructArrayArgumentPlanner(copiers, members),
                ]),
                new HandleRefArgumentPlanner(members),
                new DelegateArgumentPlanner(delegates, called, members),
                new HandleArgumentPlanner(handles, members),
                new PassThroughArgumentPlanner(),
            ],
            [
                new StructResultPlanner(structs),
                new ScalarResultPlanner(scalars, members),
                new StringResultPlanner(strings, members),
                new ValueResultPlanner(),
                new DelegateResultPlanner(delegates, members),
                new HandleResultPlanner(handles, constructors, members),
            ]);
    }
}
