// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// What the HTTP cases talk to, below /http/. Each request that has to wait for another names it with ?id=, so the cases
// follow the order of events and not a clock.

const prefix = "/http/";

export const isHttpCase = url => new URL(url, "http://localhost").pathname.startsWith(prefix);

// Answers a request below /http/.
export function createHttpCaseServer() {
  const events = new Map();
  const event = name => {
    if (!events.has(name)) {
      let happen;
      const happened = new Promise(resolve => { happen = resolve; });
      events.set(name, { happen, happened });
    }
    return events.get(name);
  };
  const reply = (response, body, headers = {}) => {
    response.writeHead(200, { "content-type": "application/octet-stream", "cache-control": "no-store", ...headers });
    response.end(body);
  };
  const routes = {
    // Sends back what it got.
    async echo(request, response) {
      const chunks = [];
      for await (const chunk of request) chunks.push(chunk);
      reply(response, Buffer.concat(chunks), { "x-method": request.method, "x-reply": request.headers["x-ask"] ?? "" });
    },
    // Sends the first part of a body, and the rest once the program asks for /http/continue.
    async parts(_request, response, id) {
      response.writeHead(200, { "content-type": "application/octet-stream", "cache-control": "no-store" });
      response.write(Buffer.alloc(8192, 1));
      await event(`continue ${id}`).happened;
      response.end(Buffer.alloc(100, 2));
    },
    continue(_request, response, id) {
      event(`continue ${id}`).happen();
      reply(response, "");
    },
    // Never answers. /http/started and /http/ended say when it began and when the client gave up.
    hang(_request, response, id) {
      event(`started ${id}`).happen();
      response.on("close", event(`ended ${id}`).happen);
    },
    // Sends the start of a body and no more.
    stall(_request, response, id) {
      response.writeHead(200, { "content-type": "application/octet-stream", "cache-control": "no-store" });
      response.write(Buffer.alloc(4, 1));
      response.on("close", event(`ended ${id}`).happen);
    },
    // Whether /http/hang has been asked yet.
    reached(_request, response, id) {
      reply(response, `${events.has(`started ${id}`)}`);
    },
    async started(_request, response, id) {
      await event(`started ${id}`).happened;
      reply(response, "started");
    },
    async ended(_request, response, id) {
      await event(`ended ${id}`).happened;
      reply(response, "ended");
    },
    // Breaks the connection off instead of answering.
    broken({ headers, socket }) {
      // The server starts an answer before it closes. Chromium and Firefox take the start of one for an empty answer, so
      // they get none.
      if (/AppleWebKit(?!.*Chrome)/u.test(headers["user-agent"])) socket.write("HTTP/1.1 200 OK\r\nContent-Le", () => socket.destroy());
      else socket.destroy();
    },
  };
  return async (request, response) => {
    const { pathname, searchParams } = new URL(request.url, "http://localhost");
    await routes[pathname.slice(prefix.length)](request, response, searchParams.get("id"));
  };
}
