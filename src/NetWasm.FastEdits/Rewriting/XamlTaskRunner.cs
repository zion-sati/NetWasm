// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.CodeAnalysis;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.HandOvers;
using NetWasm.Hosting.Build.MsBuild;
using Task = System.Threading.Tasks.Task;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>
/// Runs Avalonia's own task in this process, as urgently as whoever asks for it. Nothing can stop it. Whoever no longer needs a
/// run leaves it to end by itself.
/// </summary>
internal sealed class XamlTaskRunner(IAssemblyFolderWriter folders, ITaskLoader tasks) : IXamlTaskRunner
{
    private const string TaskType = "Avalonia.Build.Tasks.CompileAvaloniaXamlTask";
    private const string Program = "AssemblyFile";
    // Not the name of an edit: placing one clears those away, and a run may still be at work then.
    private const string Prefix = "xaml-";
    // Where the task writes. It is data of the program's assembly.
    private const string Output = "AvaloniaCompileOutput";

    private readonly IAssemblyFolderWriter _folders = folders ?? throw new ArgumentNullException(nameof(folders));
    private readonly ITaskLoader _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
    private readonly Lock _running = new();
    private (string File, Type Type)? _loaded;

    public EmittedAssembly Run(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(source);
        var priority = Thread.CurrentThread.Priority;
        return Task.Factory.StartNew(() => RunNext(build, task, source, priority, cancellationToken), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
            .WaitAsync(cancellationToken).GetAwaiter().GetResult();
    }

    // The task is made for a process that runs one at a time.
    private EmittedAssembly RunNext(EditBuild build, XamlTask task, EmittedAssembly source, ThreadPriority priority, CancellationToken cancellationToken)
    {
        Thread.CurrentThread.Priority = priority;
        lock (_running)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Without its own folder the project was cleaned, and the build that comes makes it.
            if (!Directory.Exists(build.Folder)) throw new BuildNeededException("The folder of the edits is gone.");
            // Of a process that ended in the middle of a run. This one has no other run now.
            foreach (var old in Directory.GetDirectories(build.Folder, Prefix + "*").Where(static path => EditFolderName.Is(Path.GetFileName(path)[Prefix.Length..]))) Delete(old);
            var folder = Path.Combine(build.Folder, Prefix + RandomNumberGenerator.GetHexString(EditFolderName.Length, lowercase: true));
            try
            {
                _folders.Write(folder, build.AssemblyName, source);
                return Run(task, Path.Combine(folder, build.AssemblyName + ".dll"), Path.Combine(folder, "done", build.AssemblyName + ".dll"));
            }
            finally
            {
                Delete(folder);
            }
        }
    }

    // What is in use now goes with the next run.
    private static void Delete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
        }
    }

    private EmittedAssembly Run(XamlTask task, string program, string output)
    {
        var type = Load(task.File);
        var run = (ITask)Activator.CreateInstance(type)!;
        var log = new XamlTaskLog();
        run.BuildEngine = log;
        foreach (var (name, value) in task.Values)
        {
            var property = type.GetProperty(name)!;
            property.SetValue(run, property.PropertyType == typeof(bool) ? BuildBoolean.Parse(value) : Convert.ChangeType(value, property.PropertyType, CultureInfo.InvariantCulture));
        }
        foreach (var (name, files) in task.Files) type.GetProperty(name)!.SetValue(run, files.Select(static ITaskItem (file) => new TaskItem(LiteralText.Of(file))).ToArray());
        type.GetProperty(Program)!.SetValue(run, new TaskItem(LiteralText.Of(program), new Dictionary<string, string> { [Output] = LiteralText.Of(output) }));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        if (!run.Execute()) throw new NoFastEditsException($"Avalonia's step fails: {string.Join(Environment.NewLine, log.Errors)}");
        return new([.. File.ReadAllBytes(output)], [.. File.ReadAllBytes(Path.ChangeExtension(output, ".pdb"))], []);
    }

    // Once for all runs, since its code is compiled at the first.
    private Type Load(string file)
    {
        if (_loaded is { } loaded && loaded.File == file) return loaded.Type;
        var type = _tasks.Load(file).GetType(TaskType, throwOnError: true)!;
        _loaded = (file, type);
        return type;
    }
}
