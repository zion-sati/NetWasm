// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// Composes what the two build tasks run.
internal static class ConstantRegexFactory
{
    public static IConstantRegexCallReader Calls() => new ConstantRegexCallReader(
        new RegexMemberReader(new CSharpTypeNameProvider(), new RegexOverloadValidator()), ConstantCalls(), new RegexDeclarationReader());

    public static IConstantCallReader ConstantCalls()
    {
        var operands = new Int32OperandReader();
        return new ConstantCallReader(new RawCilInstructionReader(new RawCilBranchTargetReader()), new HandlerStackReader(),
            new InstructionStackEffectReader(
                [
                    new DuplicateStackEffectRule(),
                    new LeaveStackEffectRule(),
                    new StringConstantStackEffectRule(operands),
                    new Int32ConstantStackEffectRule(operands),
                    new CallStackEffectRule(operands, new CallStackEffectReader()),
                ],
                new DeclaredStackEffectReader()));
    }

    public static IGeneratedRegexSourceWriter Source()
    {
        var names = new GeneratedRegexMethodNamer();
        return new GeneratedRegexSourceWriter(names, new RegexPatternSourceWriter(names, new AsciiLiteralWriter()),
            new RegexReplacementSourceWriter(names));
    }

    public static IRegexCallReplacementReader Replacements() => new RegexCallReplacementReader(Calls(), new RegexDeclarationValidator(),
        new GeneratedRegexMethodReader(), new GeneratedRegexMethodNamer());
}
