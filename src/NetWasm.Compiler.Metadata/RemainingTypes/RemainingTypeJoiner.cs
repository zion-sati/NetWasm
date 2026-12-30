// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

public sealed class RemainingTypeJoiner(IOlderAssemblyReader files) : IRemainingTypeJoiner
{
    private readonly IOlderAssemblyReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public MetadataCompilationSnapshot Join(MetadataCompilationSnapshot edited, CompilationInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.OlderImages.IsEmpty) return edited;
        var remaining = new RemainingDefinitions(edited, [.. inputs.OlderImages.Select(image =>
            (_files.Read(image, edited.Assemblies.Single(assembly => assembly.Identity.Name == image.Assembly), inputs), image.Types))]);
        return edited with
        {
            Remaining = remaining,
            Types = [.. edited.Types, .. remaining.Sources.SelectMany(static source => source.Types.Select(type => source.File.Types[type]))],
            Methods = [.. edited.Methods, .. remaining.Sources.SelectMany(static source => source.File.Methods.Values.Where(method => source.Types.Contains(method.DeclaringType.MetadataToken)))],
        };
    }
}
