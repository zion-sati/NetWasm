// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// CoreLib's ReturnedValues: ref structs, which System.ValueTuple's are not, so that a value may be a span.
internal sealed class ReturnedValueMembersResolver(ITypeFinder types, IMethodRepository methods, IFieldRepository fields) : IReturnedValueMembersResolver
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public ReturnedValueMembers Resolve(ImmutableArray<CliTypeIdentity> values)
    {
        var definition = _types.FindType(
            string.Create(CultureInfo.InvariantCulture, $"System.Runtime.CompilerServices.ReturnedValues`{values.Length}"), "a method that returns its arguments");
        ImmutableArray<CliTypeIdentity> held = [.. values.Select(Held)];
        var type = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(definition), held);
        var constructor = definition.Methods.Select(_methods.GetMethod).Single(static method => method.Name == ".ctor");
        var items = definition.Fields.Select(_fields.GetField).ToDictionary(static field => field.Name, StringComparer.Ordinal);
        return new(
            type,
            new(constructor, type, [], new MethodSignatureModel(
                constructor.Signature.ReturnSignatureType,
                [.. constructor.Signature.ParameterSignatureTypes.Select(parameter => parameter.Substitute(held, []))])),
            [.. held.Select((value, index) => new FieldInstanceModel(items[string.Create(CultureInfo.InvariantCulture, $"Item{index + 1}")], type, value))]);
    }

    // A pointer is no type argument: it is held as the number it is.
    private static CliTypeIdentity Held(CliTypeIdentity value) =>
        value.StackKind == CliValueKind.NativeInt ? CliTypeIdentity.FromStackKind(CliValueKind.NativeInt) : value;
}
