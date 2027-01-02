// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class DescriptorNameWriter(
    IDescriptorFieldWriter fields,
    ReachableProgram program,
    ManagedStaticDataBuildState state) : IDescriptorNameWriter
{
    private readonly IDescriptorFieldWriter _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ReachableProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public void Write(byte[] descriptor, TypeDefinitionModel type, string identity, string name)
    {
        if (!_program.NamedMemberDescriptors.Contains(identity))
        {
            return;
        }
        var address = _state.Strings.TryGetValue(name, out var layout)
            ? layout.Address.Value
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"member name '{name}' was not assigned static storage"));
        _fields.Write(descriptor, type, "MetadataName", DescriptorValue.Address(address));
    }
}
