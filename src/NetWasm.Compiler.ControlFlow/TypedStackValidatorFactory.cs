// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.ControlFlow;

public sealed class TypedStackValidatorFactory(
    IStackTypeCompatibilityValidator stackTypeCompatibility) : ITypedStackValidatorFactory
{
    private readonly IStackTypeCompatibilityValidator _stackTypeCompatibility =
        stackTypeCompatibility ??
        throw new ArgumentNullException(nameof(stackTypeCompatibility));

    public ITypedStackValidator Create(
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods)
    {
        var targets = new MethodTargetReader(methods);
        var values = new ExpectedValuePopper(_stackTypeCompatibility);
        var coerced = new CoercedValuePopper(values);
        var arguments = new ArgumentPopper(coerced);
        var integers = new IntegerPopper();
        var numbers = new NumericPairPopper();
        var integerPairs = new IntegerPairPopper(numbers);
        return new TypedStackValidator(
            new EntryStackFinder(),
            new InstructionStackEffectApplier(
            [
                new AdditiveStackRule(numbers, integerPairs),
                new ArithmeticStackRule(numbers, integerPairs, integers),
                new ArrayStackRule(coerced),
                new CallStackRule(types, targets, arguments, values),
                new ComparisonStackRule(),
                new ConstantStackRule(),
                new ConstructionStackRule(types, targets, arguments),
                new ControlTransferStackRule(coerced, values),
                new ConversionStackRule(integers),
                new FieldStackRule(fields, coerced),
                new IndirectCallStackRule(arguments, values),
                new MemoryStackRule(values, coerced),
                new ObjectStackRule(coerced),
                new PrefixStackRule(),
                new RectangularArrayStackRule(values),
                new ReflectionStackRule(values),
                new ShiftStackRule(integers),
                new StaticDataStackRule(values),
                new ValueStackRule(),
                new VariableStackRule(types, coerced),
                new VirtualFunctionStackRule(targets, values),
            ]),
            new StackMerger());
    }
}
