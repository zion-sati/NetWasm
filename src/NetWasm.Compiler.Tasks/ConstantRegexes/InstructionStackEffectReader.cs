// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// Asks each rule in turn; an instruction none of them knows does what its opcode declares.
internal sealed class InstructionStackEffectReader(IReadOnlyList<IInstructionStackEffectRule> rules, IInstructionStackEffectReader declared)
    : IInstructionStackEffectReader
{
    private readonly IReadOnlyList<IInstructionStackEffectRule> _rules = rules ?? throw new ArgumentNullException(nameof(rules));
    private readonly IInstructionStackEffectReader _declared = declared ?? throw new ArgumentNullException(nameof(declared));

    public InstructionStackEffect Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) =>
        _rules.Select(rule => rule.Read(code, instruction, stack)).FirstOrDefault(effect => effect is not null) ??
        _declared.Read(code, instruction, stack);
}
