// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// A file of the origin private file system that C# in a worker reads and writes where it is. A browser has these files
// only in a secure context.
import { createWorker, mount, sync, unmount } from "./browser/BrowserWorker.worker-client.mjs";

const path = "/data/file.bin";
const inPlace = { inPlace: true };

function check(condition, label) {
  if (!condition) throw new Error(label);
}

async function refused(call, message) {
  const error = await call().then(() => null, error => error);
  check(message.test(error?.message), `Expected ${message}, not ${error}.`);
}

async function run() {
  const folder = await navigator.storage?.getDirectory?.().catch(() => undefined);
  if (folder === undefined) return "left out: this browser has no private files here";
  const handle = await folder.getFileHandle("netwasm-in-place", { create: true });
  let worker = await createWorker();
  await mount(path, handle, inPlace);
  const edited = await worker.editFile(path);
  check(edited === "3000000 True 2000000 2000003 True", `C# edited the file: ${edited}.`);
  await sync(path);
  check((await handle.getFile()).size === 2_000_003, "The file does not have what C# wrote.");
  await refused(() => mount("/data/again", handle, inPlace), /is in use/);
  await refused(() => mount("/data/folder", folder, inPlace), /must be a FileSystemFileHandle/);
  await refused(() => createWorker(), /only one worker at a time/);

  // The worker's end unlocks the file, for the next worker to open.
  await worker.dispose();
  worker = await createWorker();
  check(await worker.editFile(path) === edited, "A later worker could not use the file.");
  await unmount(path);
  const writable = await handle.createWritable();
  await writable.write("text");
  await writable.close();
  await mount(path, handle, inPlace);
  check(await worker.readFile(path) === "text", "C# did not read what the page wrote.");
  worker.terminate();
  return "passed";
}

const result = document.querySelector("#result");
try {
  result.textContent = await run();
  document.body.dataset.state = "passed";
} catch (error) {
  result.textContent = `${error}\n${error?.stack}`;
  document.body.dataset.state = "failed";
}
