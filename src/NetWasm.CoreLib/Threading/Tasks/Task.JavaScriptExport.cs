// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.JavaScript;

namespace System.Threading.Tasks;

public partial class Task
{
    // An async export whose task has not completed: the host settles its Promise once the task has, as .NET's browser
    // runtime does with a continuation that calls ResolveOrRejectPromise. The handle is the host's name for the task.
    internal void NotifyJavaScriptInterop(int handle) => AddCompletionAction(new JavaScriptCompletion(handle));

    private sealed class JavaScriptCompletion(int handle) : ITaskCompletionAction
    {
        // The host only takes note: it settles the Promise after this code has returned to it.
        public bool InvokeMayRunArbitraryCode => false;

        public void Invoke(Task completingTask) => Completed(handle);

        [JSImport("task_completed", "netwasm.host.v1")]
        private static extern void Completed(int handle);
    }
}
