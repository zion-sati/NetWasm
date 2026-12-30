// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The calls that tell reachability the program reads generic arguments, generic definitions, declaring types, element types, Nullable<T>'s T, assemblies or member names, so the compiler emits their runtime facts. A call that inlining removed would hide that need, so the
// inliner keeps these calls.
internal static class ReachabilityMarkers
{
    public static bool RequiresGenericArguments(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.Type" && method.Definition.Name == "GetGenericArguments";

    // The table reader Type.DeclaringType calls, which overrides MemberInfo's, so a call through
    // MemberInfo reaches it as well.
    public static bool RequiresDeclaringTypes(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "DeclaringType";

    // The table reader Type.GetGenericTypeDefinition calls.
    public static bool RequiresGenericDefinitions(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "GenericDefinition";

    // The table readers Type.Assembly and Assembly.GetEntryAssembly call, and those of an assembly's resources, name
    // and enumeration, which read assemblies by the same indexes.
    public static bool RequiresAssemblies(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" &&
        method.Definition.Name is "Assembly" or "EntryAssembly" or "AssemblyCapacity" or
            "ManifestResources" or "AssemblyDisplayName" or "AssemblyCount";

    // The table reader Assembly's manifest resource members call: the program's embedded resources.
    public static bool RequiresManifestResources(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "ManifestResources";

    // The table reader Assembly.GetName and FullName call: each assembly's display name.
    public static bool RequiresAssemblyNames(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "AssemblyDisplayName";

    // The table reader AppDomain.GetAssemblies and Assembly.Load call: every assembly in the program.
    public static bool RequiresAssemblyEnumeration(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "AssemblyCount";

    // The table reader Type.GetElementType calls.
    public static bool RequiresElementTypes(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "ElementType";

    // The table reader Type.IsAssignableFrom calls for a Nullable<T> target: each Nullable<T>'s T.
    public static bool RequiresNullableUnderlyingTypes(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "NullableUnderlying";

    // The table reader Type.Attributes and the queries built on it call.
    public static bool RequiresTypeAttributes(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "Attributes";

    // The table reader Type.GetInterfaces calls.
    public static bool RequiresInterfaces(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.RuntimeTypeTable" && method.Definition.Name == "Interfaces";

    // Type.MakeArrayType, which returns the array type the type table holds: a program that reaches it carries the
    // array types of the elements it can read.
    public static bool MakesArrayTypes(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.Type" && method.Definition.Name == "MakeArrayType";

    public static bool RequiresMemberNames(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.Reflection.MemberInfo" && method.Definition.Name == "get_Name";

    // The scans of the type table that can return a class, struct or generic instantiation the program never named in
    // a typeof or allocated: Type.GetType and Assembly.GetType by name, MakeGenericType's instantiation lookup,
    // GetNestedTypes and Assembly.GetTypes. A program that reaches one can make any registered type's Type object.
    // Reachability reads a scan by the method reached, so the inliner keeps its calls as it keeps a [NoInlining]
    // method's. It is not a marker: its body is its own IL, so a call with known arguments reaches a copy, which keeps
    // the method's definition and so still reads as a scan.
    public static bool ScansTypeTable(MethodInstanceModel method) => ScansTypeTable(method.DeclaringType.FullName, method.Definition);

    public static bool ScansTypeTable(string? declaringType, MethodDefinitionModel method) => declaringType switch
    {
        "System.Type" => method.Name is "FindByName" or "FindConstructedType" or "GetNestedTypes",
        "System.Reflection.RuntimeAssembly" => method.Name == "Types",
        _ => false,
    };

    // Of the scans, the lookup of one definition's instantiation. A body that gives it the definition as a typeof can make
    // only that definition's (TypeSwitches.ConstructedTypeLookupReader).
    public static bool FindsConstructedType(MethodInstanceModel method) =>
        method.DeclaringType.FullName == "System.Type" && method.Definition.Name == "FindConstructedType";

    public static bool IsMarker(MethodInstanceModel method) =>
        RequiresGenericArguments(method) ||
        RequiresDeclaringTypes(method) ||
        RequiresGenericDefinitions(method) ||
        RequiresAssemblies(method) ||
        RequiresElementTypes(method) ||
        RequiresNullableUnderlyingTypes(method) ||
        RequiresTypeAttributes(method) ||
        RequiresInterfaces(method) ||
        MakesArrayTypes(method) ||
        RequiresMemberNames(method);
}
