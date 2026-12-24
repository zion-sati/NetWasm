// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class EnumIntrinsicReader(
    IEnumMetadataRequirementClassifier enumMetadataRequirements,
    ITypeDefinitionResolver typeDefinitions,
    IAllocatedStringReader strings) : IEnumIntrinsicReader
{
    private readonly IEnumMetadataRequirementClassifier _enumMetadataRequirements =
        enumMetadataRequirements ?? throw new ArgumentNullException(nameof(enumMetadataRequirements));
    private readonly ITypeDefinitionResolver _typeDefinitions =
        typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IAllocatedStringReader _strings =
        strings ?? throw new ArgumentNullException(nameof(strings));

    public ImmutableArray<EnumMetadataRequirement> Read(
        MethodInstanceModel method, RuntimeIntrinsic intrinsic, ReachabilityRequirements into)
    {
        if (!IsEnumIntrinsic(intrinsic)) return [];
        var enumRequirements = ImmutableArray.CreateBuilder<EnumMetadataRequirement>();
        var enumTypes = ImmutableArray.CreateBuilder<EntityKey>();
        AddClosedEnumTypes(method.MethodArguments, enumTypes);
        into.Types.AddRange(enumTypes);
        var payload = _enumMetadataRequirements.Classify(
            intrinsic, !method.MethodArguments.IsEmpty, method.Definition.Name);
        if (payload != EnumMetadataPayload.None)
        {
            if (method.MethodArguments.IsEmpty)
            {
                enumRequirements.Add(new(null, payload));
            }
            else
            {
                foreach (var enumType in enumTypes)
                {
                    enumRequirements.Add(new(enumType, payload));
                }
            }
        }
        if ((payload & EnumMetadataPayload.Names) != 0)
        {
            _strings.Read(into);
        }
        return enumRequirements.ToImmutable();
    }

    private static bool IsEnumIntrinsic(RuntimeIntrinsic intrinsic) => intrinsic is
        RuntimeIntrinsic.EnumEquals or
        RuntimeIntrinsic.EnumGetHashCode or
        RuntimeIntrinsic.EnumCompareTo or
        RuntimeIntrinsic.EnumGetTypeCode or
        RuntimeIntrinsic.EnumHasFlag or
        RuntimeIntrinsic.EnumGetNames or
        RuntimeIntrinsic.EnumGetName or
        RuntimeIntrinsic.EnumGetValues or
        RuntimeIntrinsic.EnumIsDefined or
        RuntimeIntrinsic.EnumGetMetadata or
        RuntimeIntrinsic.EnumGetUnderlyingType or
        RuntimeIntrinsic.EnumToString or
        RuntimeIntrinsic.EnumFormat or
        RuntimeIntrinsic.EnumToObject or
        RuntimeIntrinsic.EnumConvert;

    private void AddClosedEnumTypes(
        ImmutableArray<CliTypeIdentity> methodArguments,
        ImmutableArray<EntityKey>.Builder types)
    {
        foreach (var argument in methodArguments)
        {
            if (argument.ContainsGenericParameters ||
                argument.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation))
            {
                continue;
            }
            var definition = _typeDefinitions.ResolveTypeIdentity(argument);
            if (definition.IsEnum)
            {
                types.Add(definition.Key);
            }
        }
    }
}
