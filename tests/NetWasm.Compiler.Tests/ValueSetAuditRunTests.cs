// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The audit run (NETWASM_TEST_VALUE_SET_AUDIT=1) audits what a test compiles: this class is part of each run, and fails in one
// that does not.
public sealed class ValueSetAuditRunTests
{
    private static readonly bool Audits = Environment.GetEnvironmentVariable("NETWASM_TEST_VALUE_SET_AUDIT") == "1";

    [Fact]
    public void ATestsCompileIsAuditedInTheAuditRun() => Assert.Equal(Audits, Compiled(new("entry.dll", [], "Application", "Run", [])).ValueSetAudit);

    [Fact]
    public void ATestThatAsksForTheAuditGetsIt() =>
        Assert.True(Compiled(new("entry.dll", [], "Application", "Run", []) { ValueSetAudit = true }).ValueSetAudit);

    private static CompilerOptions Compiled(CompilerOptions options)
    {
        var services = new Services();
        Assert.Throws<NotSupportedException>(() => NetWasmCompiler.Compile(services, options));
        return services.Options!;
    }

    private sealed class Services : IServiceProvider, INetWasmCompiler
    {
        public CompilerOptions? Options { get; private set; }

        public object GetService(Type serviceType) => this;

        public CompilationResult Compile(CompilerOptions options)
        {
            Options = options;
            throw new NotSupportedException();
        }
    }
}
