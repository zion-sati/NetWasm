// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Correctness;

internal sealed record LinkedCorpusBuildStepResult(LinkedCorpusBuildStep Step, QualifiedProcessResult Result);

internal sealed class LinkedCorpusBuildException(
    LinkedCorpusBuildStage stage,
    ImmutableArray<LinkedCorpusBuildStepResult> completed) :
    Exception(Describe(stage, completed[^1].Result), completed[^1].Result.LaunchException)
{
    public LinkedCorpusBuildStage Stage { get; } = stage;
    public ImmutableArray<LinkedCorpusBuildStepResult> Completed { get; } = completed;

    // With what the tool printed: a run on another machine leaves only this message.
    private static string Describe(LinkedCorpusBuildStage stage, QualifiedProcessResult result) =>
        $"linked corpus build failed at {stage}: {result.Completion}, exit code {result.ExitCode}, after " +
        $"{result.Elapsed.TotalSeconds:F1} s\n{result.StandardError}\n{result.StandardOutput}";
}

internal interface ILinkedCorpusBuildExecutor
{
    ImmutableArray<LinkedCorpusBuildStepResult> Execute(
        LinkedCorpusBuildPlan plan, CancellationToken cancellationToken = default);
}

internal sealed class LinkedCorpusBuildExecutor(
    IQualifiedProcessRunner processes,
    ILinkedRuntimeCallRedirector runtimeCalls) : ILinkedCorpusBuildExecutor
{
    private readonly IQualifiedProcessRunner _processes =
        processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly ILinkedRuntimeCallRedirector _runtimeCalls =
        runtimeCalls ?? throw new ArgumentNullException(nameof(runtimeCalls));

    public ImmutableArray<LinkedCorpusBuildStepResult> Execute(
        LinkedCorpusBuildPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Steps.IsDefaultOrEmpty)
            throw new ArgumentException("linked build plan must contain stages", nameof(plan));
        var completed = ImmutableArray.CreateBuilder<LinkedCorpusBuildStepResult>();
        foreach (var step in plan.Steps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = _processes.Run(step.Process, cancellationToken);
            completed.Add(new(step, result));
            if (!result.Succeeded)
                throw new LinkedCorpusBuildException(step.Stage, completed.ToImmutable());
            // Before the merge, which encodes the calls anew.
            if (step.Stage == LinkedCorpusBuildStage.NativeRuntime)
                _runtimeCalls.Redirect(plan.RuntimeModulePath, plan.RuntimeLayoutPath);
        }
        return completed.ToImmutable();
    }
}
