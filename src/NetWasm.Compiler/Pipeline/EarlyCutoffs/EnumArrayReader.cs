// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Enum.GetValues of a Type makes an array of any enum there is, or of its numbers (EnumTypeRootContributor).
internal sealed class EnumArrayReader(ITypeFinderFactory finders, IProgramItemHasher hasher) : IEnumArrayReader
{
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<CliTypeIdentity> Read(IEnumerable<CliTypeIdentity> types, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var enums = types.Where(static type => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation)
            .Select(type => (Type: type, Definition: metadata.TypeDefinitions.ResolveTypeIdentity(type))).Where(static type => type.Definition.IsEnum).ToArray();
        return enums.Length == 0 || !IsAsked() ? [] : enums.SelectMany(static type => new[] { CliTypeIdentity.SzArray(type.Type), CliTypeIdentity.SzArray(type.Definition.EnumUnderlyingType) });

        bool IsAsked()
        {
            var owner = _finders.Create(request.Metadata).FindType("System.Enum", "arrays of an enum's values");
            return owner.Methods.Select(metadata.Methods.GetMethod).Where(static method => method.GenericArity == 0)
                .Where(method => metadata.Intrinsics.TryGetIntrinsic(method.Key, out var intrinsic) && intrinsic == RuntimeIntrinsic.EnumGetValues)
                .Select(method => new ReachabilityMethodReference(CilOperation.Call, new(method, CliTypeIdentity.FromDefinition(owner), [], method.Signature)))
                .Any(call => request.Inputs.Previous.Items.Contains(_hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(call))));
        }
    }
}
