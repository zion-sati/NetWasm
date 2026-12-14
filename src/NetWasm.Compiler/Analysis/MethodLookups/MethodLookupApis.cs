// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal enum LookupKind
{
    Method,
    Property,
    Field,
}

// What each argument of a lookup call is for; the arguments but the Type are the constants the reducer reads.
internal enum LookupArgument
{
    Name,
    Flags,
    // A Binder or ParameterModifier[] argument, which must be null.
    Null,
    // GetProperty's Type? returnType: null or typeof(T).
    ReturnType,
    // A Type[]: the parameter types of a method, or the index parameter types of a property.
    Types,
}

internal static class MethodLookupApis
{
    // The lookups RuntimeTypeMethodLookupReducer answers: Type.GetMethod(string, BindingFlags, Binder?, Type[],
    // ParameterModifier[]?), every Type.GetProperty overload that starts with the name and takes only flags, a
    // return type, index parameter types, a binder and modifiers, and Type.GetField(string) and (string, BindingFlags).
    internal static bool IsLookup(MethodInstanceModel method) => Describe(method) is not null;

    // The kind of lookup a call is and what each of its arguments is, or null for any other method.
    internal static (LookupKind Kind, ImmutableArray<LookupArgument> Arguments)? Describe(MethodInstanceModel method)
    {
        if (method.Definition.IsStatic || method.DeclaringType.FullName != "System.Type")
        {
            return null;
        }
        var parameters = method.Signature.ParameterSignatureTypes;
        switch (method.Definition.Name)
        {
            case "GetMethod" when parameters is [_, { FullName: "System.Reflection.BindingFlags" }, _, _, _]:
                return (LookupKind.Method, [LookupArgument.Name, LookupArgument.Flags, LookupArgument.Null,
                    LookupArgument.Types, LookupArgument.Null]);
            case "GetProperty" or "GetField":
                var arguments = parameters.Select(Classify).ToImmutableArray();
                var property = method.Definition.Name == "GetProperty";
                return arguments.Length != 0 && arguments[0] == LookupArgument.Name && arguments.All(argument => argument >= 0) &&
                    (property || arguments.Length <= 2 && arguments.Skip(1).All(argument => argument == LookupArgument.Flags))
                    ? (property ? LookupKind.Property : LookupKind.Field, arguments)
                    : null;
            default:
                return null;
        }
    }

    private static LookupArgument Classify(CliTypeIdentity type) => type switch
    {
        { CanonicalName: "primitive:string" } => LookupArgument.Name,
        { FullName: "System.Reflection.BindingFlags" } => LookupArgument.Flags,
        { FullName: "System.Reflection.Binder" } => LookupArgument.Null,
        { FullName: "System.Type" } => LookupArgument.ReturnType,
        { Shape: CliTypeShape.SzArray, ElementType.FullName: "System.Type" } => LookupArgument.Types,
        { Shape: CliTypeShape.SzArray, ElementType.FullName: "System.Reflection.ParameterModifier" } => LookupArgument.Null,
        _ => (LookupArgument)(-1),
    };
}
