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
    internal static readonly ImmutableHashSet<string> OwnerTypes = ["System.Type"];

    internal static readonly ImmutableHashSet<string> Operations = ["GetMethod", "GetProperty", "GetField"];

    // The lookups RuntimeTypeMethodLookupReducer answers: Type.GetMethod(string, BindingFlags, Binder?, Type[],
    // ParameterModifier[]?), and every Type.GetProperty and Type.GetField overload, each of which starts with the name and
    // takes only flags, a return type, index parameter types, a binder and modifiers.
    internal static bool IsLookup(MethodInstanceModel method) => Describe(method) is not null;

    // The kind of lookup a call is and what each of its arguments is, or null for any other method.
    internal static (LookupKind Kind, ImmutableArray<LookupArgument> Arguments)? Describe(MethodInstanceModel method)
    {
        if (method.Definition.IsStatic || method.DeclaringType.FullName != "System.Type")
        {
            return null;
        }
        var parameters = method.Signature.ParameterSignatureTypes;
        return method.Definition.Name switch
        {
            // Of the GetMethod overloads, only (string, BindingFlags, Binder?, Type[], ParameterModifier[]?) takes five.
            "GetMethod" when parameters.Length == 5 => (LookupKind.Method, [LookupArgument.Name, LookupArgument.Flags,
                LookupArgument.Null, LookupArgument.Types, LookupArgument.Null]),
            "GetProperty" => (LookupKind.Property, [.. parameters.Select(Classify)]),
            "GetField" => (LookupKind.Field, [.. parameters.Select(Classify)]),
            _ => null,
        };
    }

    private static LookupArgument Classify(CliTypeIdentity type) => type switch
    {
        { CanonicalName: "primitive:string" } => LookupArgument.Name,
        { FullName: "System.Reflection.BindingFlags" } => LookupArgument.Flags,
        { FullName: "System.Type" } => LookupArgument.ReturnType,
        { ElementType.FullName: "System.Type" } => LookupArgument.Types,
        // A Binder or a ParameterModifier[].
        _ => LookupArgument.Null,
    };
}
