// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class IntrinsicHelperResolver(ITypeFinder typeFinder, IMethodRepository methods) : IIntrinsicHelperResolver
{
    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodInstanceModel? Resolve(RuntimeIntrinsic intrinsic) => intrinsic switch
    {
        RuntimeIntrinsic.EnumToString or RuntimeIntrinsic.EnumFormat => ResolveEnumFormat(),
        RuntimeIntrinsic.ValueTypeEquals => ResolveEqualsByFirst(),
        RuntimeIntrinsic.ValueTypeGetHashCode => ResolveValueTypeHashCode(),
        _ => null,
    };

    private MethodInstanceModel ResolveEqualsByFirst()
    {
        var objectType = _typeFinder.FindType("System.Object", "Equals or GetHashCode on a struct that does not override it");
        var method = objectType.Methods
            .Select(_methods.GetMethod)
            .ContractMember(candidate =>
                candidate.Name == "EqualsByFirst" &&
                candidate.IsStatic &&
                candidate.Signature.ParameterTypes.Length == 2,
                "System.Object", "EqualsByFirst", "as a static method of 2 parameter(s)");
        var declaringType = CliTypeIdentity.Named(
            objectType.Key.Assembly,
            objectType.Namespace,
            objectType.Name,
            isValueType: false);
        return new(method, declaringType, [], method.Signature);
    }

    private MethodInstanceModel ResolveValueTypeHashCode()
    {
        var objectType = _typeFinder.FindType("System.Object", "Equals or GetHashCode on a struct that does not override it");
        var method = objectType.Methods
            .Select(_methods.GetMethod)
            .ContractMember(candidate =>
                candidate.Name == "GetValueHashCode" &&
                candidate.IsStatic &&
                candidate.Signature.ParameterTypes.Length == 1,
                "System.Object", "GetValueHashCode", "as a static method of 1 parameter(s)");
        var declaringType = CliTypeIdentity.Named(
            objectType.Key.Assembly,
            objectType.Namespace,
            objectType.Name,
            isValueType: false);
        return new(method, declaringType, [], method.Signature);
    }

    private MethodInstanceModel ResolveEnumFormat()
    {
        var algorithmsType = _typeFinder.FindType("System.EnumAlgorithms", "an enum's ToString or Format");
        var method = algorithmsType.Methods
            .Select(_methods.GetMethod)
            .ContractMember(candidate =>
                candidate.Name == "Format" &&
                candidate.IsStatic &&
                candidate.Signature.ParameterSignatureTypes.Length == 3 &&
                candidate.Signature.ParameterSignatureTypes[0].StackKind ==
                    CliValueKind.NativeInt,
                "System.EnumAlgorithms", "Format", "as a static method of 3 parameter(s) taking a native int first");
        var declaringType = CliTypeIdentity.Named(
            algorithmsType.Key.Assembly,
            algorithmsType.Namespace,
            algorithmsType.Name,
            isValueType: false);
        return new(method, declaringType, [], method.Signature);
    }
}
