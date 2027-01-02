// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Globalization;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal sealed class TypeSwitchGroupFactNamer : ITypeSwitchGroupFactNamer
{
    public IEnumerable<string> Name(TypeSwitchGroup group)
    {
        var names = new List<string>();
        var facts = group.Instructions;
        foreach (var type in facts.RuntimeTypes) names.Add("r:" + type.CanonicalName);
        foreach (var type in facts.TypeObjects) names.Add("o:" + type.CanonicalName);
        foreach (var type in facts.ConstructedTypes) names.Add("c:" + type.CanonicalName);
        foreach (var type in facts.AllocatedTypes) names.Add("a:" + type.CanonicalName);
        foreach (var type in facts.Types) names.Add("t:" + type);
        foreach (var literal in facts.Strings) names.Add("s:" + literal);
        foreach (var method in facts.Methods) names.Add($"m:{(int)method.Operation}:{method.Method.CanonicalName}");
        foreach (var entity in facts.Entities) names.Add($"e:{(int)entity.Operation}:{entity.Entity}");
        foreach (var field in facts.Fields) names.Add("f:" + field.CanonicalName);
        foreach (var dispatch in facts.Dispatches)
        {
            var declaration = dispatch.Declaration;
            names.Add($"d:{(int)declaration.Operation}:{declaration.Declaration.CanonicalName}:{declaration.ReceiverBound?.CanonicalName}");
        }
        foreach (var method in facts.CallableMethods) names.Add("l:" + method.CanonicalName);
        foreach (var method in facts.MethodDescriptors) names.Add("md:" + method.CanonicalName);
        foreach (var field in facts.FieldDescriptors) names.Add("fd:" + field.CanonicalName);
        foreach (var method in facts.NativeCallbacks) names.Add("n:" + method.CanonicalName);
        foreach (var site in facts.CallSites)
            names.Add($"k:{(int)site.Operation}:{site.TargetIdentity.CanonicalName}:{site.Target.CanonicalName}:{site.ConstrainedType?.CanonicalName}");
        foreach (var requirement in group.Exceptions) names.Add($"x:{(int)requirement.Kind}:{requirement.TypeName}");
        foreach (var region in group.Regions)
        {
            if (region.CatchType is { } catchType) names.Add("h:" + catchType);
        }
        foreach (var definition in facts.LookedUpDefinitions) names.Add("u:" + definition.CanonicalName);
        foreach (var type in group.RequiredTypes) names.Add("q:" + type.CanonicalName);
        names.Add("flags:" + ((facts.RequiresTypeFacts ? 1 : 0) |
            (facts.RequiresGenericArguments ? 4 : 0) | (facts.RequiresMemberNames ? 8 : 0) |
            (facts.RequiresDeclaringTypes ? 16 : 0) | (facts.RequiresGenericDefinitions ? 32 : 0) |
            (facts.RequiresAssemblies ? 64 : 0) | (facts.RequiresElementTypes ? 128 : 0) |
            (facts.RequiresTypeAttributes ? 256 : 0) | (facts.RequiresInterfaces ? 512 : 0) |
            (facts.RequiresManifestResources ? 1024 : 0) | (facts.RequiresAssemblyNames ? 2048 : 0) |
            (facts.RequiresAssemblyEnumeration ? 4096 : 0) | (facts.RequiresNullableUnderlyingTypes ? 8192 : 0) |
            (facts.LooksUpUnknownDefinition ? 16384 : 0))
            .ToString(CultureInfo.InvariantCulture));
        return names;
    }
}
