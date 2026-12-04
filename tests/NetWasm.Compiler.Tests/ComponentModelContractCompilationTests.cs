// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

public sealed class ComponentModelContractCompilationTests
{
    private const string DefaultValueSwitch = "System.ComponentModel.DefaultValueAttribute.IsSupported";

    // The contracts under the SDK's default, which leaves DefaultValueAttribute's string conversion off as Blazor
    // WebAssembly does: reading a converted value throws.
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void CompilerExecutesComponentModelContracts(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var observed = executor.Execute(new CompilationScenario(
            "ComponentModelContractFixture",
            Source,
            "ComponentModelContractFixture.EntryPoint",
            optimize,
            target,
            0,
            ImmutableArray<string>.Empty)
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add(DefaultValueSwitch, false),
        });

        Assert.Equal(31, observed);
    }

    // With the switch on, a string value converts to the attribute's type as on desktop .NET: through the type's
    // converter where the program has one, otherwise by enum and TimeSpan parsing or Convert.ChangeType. Convert can
    // reach DateTime parsing and its local time zone, so the program compiles against the platform world.
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void StringValuesConvertWhereTheSwitchAllowsIt(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var observed = executor.Execute(new CompilationScenario(
            "DefaultValueConversionFixture",
            ConversionSource,
            "DefaultValueConversionFixture.EntryPoint",
            optimize,
            target,
            0,
            ImmutableArray<string>.Empty)
        {
            Exports = [new RequestedExport("run", "DefaultValueConversionFixture.EntryPoint", "Run")],
            WitPath = Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld = "netwasm:platform/platform@1.0.0",
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add(DefaultValueSwitch, true),
        });

        Assert.Equal(31, observed);
    }

    private const string ConversionSource = """
        using System;
        using System.ComponentModel;

        namespace DefaultValueConversionFixture;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var observed = 0;
                if (new DefaultValueAttribute(typeof(int), "42").Value is 42) observed |= 1;
                if (new DefaultValueAttribute(typeof(DayOfWeek), "friday").Value is DayOfWeek.Friday) observed |= 2;
                if (new DefaultValueAttribute(typeof(TimeSpan), "00:01:30").Value is TimeSpan span &&
                    span == TimeSpan.FromSeconds(90))
                {
                    observed |= 4;
                }
                if (new DefaultValueAttribute(typeof(int), "not a number").Value is null) observed |= 8;
                var converted = new DefaultValueAttribute(typeof(int), "42");
                if (converted.Equals(new DefaultValueAttribute(42)) &&
                    converted.GetHashCode() == new DefaultValueAttribute(42).GetHashCode())
                {
                    observed |= 16;
                }
                return observed + input - input;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.ComponentModel;

        namespace ComponentModelContractFixture;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var observed = 0;
                var delayed = new MutableDefaultValueAttribute(typeof(int), "42");
                try
                {
                    _ = delayed.Value;
                }
                catch (ArgumentException error)
                {
                    if (error.Message == "Runtime instantiation of this attribute is not allowed.")
                    {
                        observed |= 1;
                    }
                }

                delayed.ReplaceValue(42);
                if ((int)delayed.Value! == 42 && delayed.Equals(new DefaultValueAttribute(42)) &&
                    delayed.GetHashCode() == new DefaultValueAttribute(42).GetHashCode())
                {
                    observed |= 2;
                }

                var first = new EditorBrowsableAttribute((EditorBrowsableState)42);
                var second = new EditorBrowsableAttribute((EditorBrowsableState)42);
                if (first.Equals(second) && first.GetHashCode() == second.GetHashCode())
                {
                    observed |= 4;
                }

                try
                {
                    _ = new InvalidEnumArgumentException("value", 42, null!);
                }
                catch (ArgumentNullException)
                {
                    observed |= 8;
                }

                var description = new DescriptionAttribute("netwasm");
                if (description.Equals(new DescriptionAttribute("netwasm")) &&
                    description.GetHashCode() == new DescriptionAttribute("netwasm").GetHashCode())
                {
                    observed |= 16;
                }

                return observed + input - input;
            }

            private sealed class MutableDefaultValueAttribute(Type type, string value) :
                DefaultValueAttribute(type, value)
            {
                internal void ReplaceValue(object? value) => SetValue(value);
            }
        }
        """;
}
