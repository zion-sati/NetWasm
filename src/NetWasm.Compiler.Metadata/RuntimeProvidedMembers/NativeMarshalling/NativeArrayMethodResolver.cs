// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// StubHelpers' array methods take the element's type and the upstream marshaler that converts it as type arguments.
internal sealed class NativeArrayMethodResolver(
    INativeMarshallingMethodFinder methods,
    ITypeFinderFactory types,
    MetadataCompilationSnapshot snapshot) : INativeArrayMethodResolver
{
    private const string StubHelpersName = "System.StubHelpers.StubHelpers";

    private static readonly CliTypeIdentity Boolean = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly INativeMarshallingMethodFinder _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ITypeFinderFactory _finders = types ?? throw new ArgumentNullException(nameof(types));
    private readonly MetadataCompilationSnapshot _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
    private ITypeFinder? _types;

    private ITypeFinder Types => _types ??= _finders.Create(_snapshot);

    public NativeArrayMethods Resolve(CliTypeIdentity element, NativeArrayElementForm form)
    {
        ImmutableArray<CliTypeIdentity> arguments = form switch
        {
            NativeArrayElementForm.Blittable => [element, Marshaler("BlittableArrayMarshaler`1", element)],
            NativeArrayElementForm.Boolean32 => [Boolean, Marshaler("BoolMarshaler`1", CliTypeIdentity.Primitive("i4", CliValueKind.I4))],
            NativeArrayElementForm.Boolean8 => [Boolean, Marshaler("BoolMarshaler`1", CliTypeIdentity.Primitive("u1", CliValueKind.I4))],
            NativeArrayElementForm.AnsiChar =>
                [CliTypeIdentity.Primitive("char", CliValueKind.I4), Marshaler("AnsiCharArrayMarshaler")],
            NativeArrayElementForm.Utf8String => [String, Marshaler("LPSTRArrayElementMarshaler")],
            _ => [String, Marshaler("LPWSTRMarshaler")],
        };
        MethodInstanceModel Method(string name) => _methods.Find(StubHelpersName, name) with { MethodArguments = arguments };
        return new(
            Space: Method("ConvertArraySpaceToNative"),
            ToNative: Method("ConvertArrayContentsToUnmanaged"),
            ToManaged: Method("ConvertArrayContentsToManaged"),
            Free: Method("ClearArrayNative"),
            FreeContents: form is NativeArrayElementForm.Utf8String or NativeArrayElementForm.Utf16String
                ? Method("FreeArrayContents")
                : null);
    }

    private CliTypeIdentity Marshaler(string name, params CliTypeIdentity[] arguments)
    {
        var definition = CliTypeIdentity.FromDefinition(
            Types.FindType("System.StubHelpers." + name, NativeMarshallingMembers.Feature));
        return arguments.Length == 0 ? definition : CliTypeIdentity.GenericInstantiation(definition, [.. arguments]);
    }
}
