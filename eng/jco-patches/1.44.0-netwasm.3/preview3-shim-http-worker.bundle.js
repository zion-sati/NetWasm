import { PassThrough, Readable, Writable } from "node:stream";
import { pipeline } from "stream/promises";
import { MessageChannel } from "node:worker_threads";
import { Agent, createServer, request } from "node:http";
import { Agent as Agent$1, request as request$1 } from "node:https";
import { isMainThread, parentPort } from "worker_threads";
// dist/nodejs/http/error.js
/**
* Custom error class for WASI http interface that properly formats payload for Jco compatibility
*
* https://bytecodealliance.github.io/jco/wit-type-representations.html#result-considerations-idiomatic-js-errors-for-host-implementations
*/
var HttpError = class HttpError extends Error {
	payload;
	/**
	* Create a new WASI http error
	* @param {string} tag - The error tag/type
	* @param {string} [message] - Human-readable error message
	* @param {any} [val] - Optional value/data for the error
	*/
	constructor(tag, message = void 0, val = void 0, opts = {}) {
		super(message || `Error: ${tag}`, { cause: opts.cause });
		this.name = "HttpError";
		this.payload = val !== void 0 ? {
			tag,
			val
		} : { tag };
	}
	static from(err) {
		if (err instanceof HttpError) return err;
		if (err?.tag) return new HttpError(err.tag, void 0, err.val);
		const e = getFirstError(err);
		let tag, val;
		switch (e.code) {
			case "ECONNRESET":
				tag = "HTTP-protocol-error";
				break;
			case "ENOTFOUND":
				tag = "DNS-error";
				val = {
					rcode: e.code,
					infoCode: e.errno < 0 ? -e.errno : e.errno
				};
				break;
			case "ECONNREFUSED":
				tag = "connection-refused";
				break;
			default:
				tag = "internal-error";
				val = e.toString();
		}
		const httpErr = new HttpError(tag, e.message, val, { cause: e });
		Error.captureStackTrace(httpErr, HttpError.from);
		return httpErr;
	}
};
function getFirstError(e) {
	if (typeof e !== "object" || e === null) return e;
	if (e.cause) return getFirstError(e.cause);
	if (e instanceof AggregateError) return getFirstError(e.errors[0]);
	return e;
}
// dist/nodejs/workers/resource-worker.js
function Router() {
	const _hooks = {
		beforeAll: null,
		ops: /* @__PURE__ */ new Map()
	};
	if (isMainThread || !parentPort) throw new Error("Router can only be used in worker threads");
	parentPort.on("message", async (msg) => {
		const { _reply, _condvar, ...rest } = msg;
		let result, error, transfer = [];
		try {
			if (_hooks.beforeAll) _hooks.beforeAll(rest);
			const handler = _hooks.ops.get(rest.op);
			if (!handler) throw new Error(`Unknown op ${rest.op}`);
			const outcome = await handler(rest);
			if (outcome && Array.isArray(outcome.transferable)) {
				result = outcome.result;
				transfer = outcome.transferable;
			} else result = outcome;
		} catch (err) {
			error = serializeError(err);
		}
		_reply.postMessage({
			result,
			error
		}, transfer);
		_reply.close();
		if (_condvar) notify(_condvar);
	});
	return {
		beforeAll(fn) {
			_hooks.beforeAll = fn;
			return this;
		},
		op(name, fn) {
			_hooks.ops.set(name, fn);
			return this;
		}
	};
}
function serializeError(err) {
	if (!(err instanceof Error)) return err;
	const serialized = {
		__resourceWorkerError: true,
		name: err.name,
		message: err.message,
		stack: err.stack
	};
	for (const key of Reflect.ownKeys(err)) serialized[key] = err[key];
	if (err.cause !== void 0) serialized.cause = serializeError(err.cause);
	return serialized;
}
function notify(condvar) {
	const lock = new Int32Array(condvar);
	Atomics.store(lock, 0, 1);
	Atomics.notify(lock, 0, 1);
}
// dist/nodejs/workers/http-worker.js
let NEXT_SERVER_ID = 0n;
let NEXT_REQUEST_ID = 0n;
Router().op("server-start", handleHttpServerStart).op("server-stop", handleHttpServerStop).op("server-next", handleNext).op("server-response", handleResponse).op("server-close", handleHttpServerClose).op("client-request", handleRequest).op("client-cancel", handleCancel);
var Queue = class {
	_items = [];
	_resolvers = [];
	constructor() {
		this._items = [];
		this._resolvers = [];
	}
	push(item) {
		if (this._resolvers.length) this._resolvers.shift()(item);
		else this._items.push(item);
	}
	async pop() {
		if (this._items.length) return this._items.shift();
		return new Promise((resolve) => {
			this._resolvers.push(resolve);
		});
	}
};
const servers = /* @__PURE__ */ new Map();
async function handleHttpServerStart({ port, host }) {
	const serverId = NEXT_SERVER_ID++;
	const pending = new Queue();
	const inflight = /* @__PURE__ */ new Map();
	const server = createServer((req, res) => {
		const requestId = NEXT_REQUEST_ID++;
		pending.push(requestId);
		inflight.set(requestId, {
			req,
			res
		});
	});
	await new Promise((resolve, reject) => {
		server.on("error", reject);
		server.listen(port, host, () => resolve(void 0));
	});
	servers.set(serverId, {
		server,
		pending,
		inflight
	});
	return serverId;
}
async function handleNext({ serverId }) {
	const srv = servers.get(serverId);
	if (!srv) throw new Error(`No such server: ${serverId}`);
	const requestId = await srv.pending.pop();
	if (requestId == null) return null;
	const { req } = srv.inflight.get(requestId);
	const { port1: tx, port2: trailers } = new MessageChannel();
	const { readable: body, writable } = new TransformStream();
	const stream = Writable.fromWeb(writable);
	pipeline(req, stream).then(() => tx.postMessage({ val: toEntries(req.trailersDistinct || req.trailers || {}) })).catch((err) => tx.postMessage({ err })).finally(() => tx.close());
	const headers = toEntries(req.headersDistinct);
	const { method, url } = req;
	return {
		result: {
			requestId,
			headers,
			body,
			trailers,
			method,
			url
		},
		transferable: [body, trailers]
	};
}
async function handleResponse({ serverId, requestId, statusCode, headers, trailers, stream }) {
	const srv = servers.get(serverId);
	if (!srv) throw new Error(`No such server: ${serverId}`);
	const entry = srv.inflight.get(requestId);
	if (!entry) throw new Error(`No inflight ${requestId}`);
	const { res } = entry;
	try {
		res.writeHead(statusCode, toObject(headers));
		if (stream) {
			await pipeline(Readable.fromWeb(stream), res, { end: false });
			const fields = await recvTrailers(trailers);
			if (fields) res.addTrailers(toObject(fields));
			res.end();
		} else res.end();
	} catch (err) {
		res.destroy(err);
		throw err;
	} finally {
		srv.inflight.delete(requestId);
	}
	return null;
}
const requests = /* @__PURE__ */ new Map();
function handleCancel({ clientRequestId }) {
	requests.get(clientRequestId)?.();
}
async function handleRequest(args) {
	const transmit = transmitReporter(args.transmit);
	try {
		return await doHandleRequest(args, transmit);
	} catch (err) {
		transmit.err(err);
		throw HttpError.from(err).payload;
	}
}
async function doHandleRequest({ url, method, headers, trailers, body, timeouts, clientRequestId }, transmit) {
	const parsed = new URL(url);
	if (parsed.protocol !== "http:" && parsed.protocol !== "https:") throw new HttpError("HTTP-protocol-error");
	const { connectTimeoutNs, firstByteTimeoutNs, betweenBytesTimeoutNs } = timeouts;
	const isHttps = parsed.protocol === "https:";
	const agent = new (isHttps ? Agent$1 : Agent)({ keepAlive: true });
	const req = (isHttps ? request$1 : request)({
		agent,
		method,
		host: parsed.hostname,
		port: parsed.port,
		path: parsed.pathname + parsed.search,
		headers: toObject(headers)
	});
	let phaseTimer;
	const startPhaseTimer = (timeoutNs, code) => {
		clearTimeout(phaseTimer);
		phaseTimer = timeoutNs ? setTimeout(() => req.emit("phase-timeout", code), msecs(timeoutNs)) : void 0;
	};
	const stopPhaseTimer = () => clearTimeout(phaseTimer);
	startPhaseTimer(connectTimeoutNs, "connection-timeout");
	req.once("socket", (socket) => {
		socket.once(isHttps ? "secureConnect" : "connect", () => startPhaseTimer(firstByteTimeoutNs, "connection-read-timeout"));
	});
	let resStarted = false;
	const response = new Promise((resolve, reject) => {
		const onResponse = (response) => {
			resStarted = true;
			cleanup();
			resolve(response);
		};
		const onConnect = (_response, socket) => {
			cleanup();
			socket.destroy();
			reject(new HttpError("HTTP-protocol-error"));
		};
		const onError = (err) => {
			cleanup();
			reject(err);
		};
		const onTimeout = (code) => {
			cleanup();
			req.on("error", () => {});
			req.destroy();
			reject(new HttpError(code));
		};
		const onClose = () => {
			cleanup();
			reject(new HttpError("connection-terminated"));
		};
		const cleanup = () => {
			stopPhaseTimer();
			requests.delete(clientRequestId);
			req.off("response", onResponse);
			req.off("connect", onConnect);
			req.off("error", onError);
			req.off("phase-timeout", onTimeout);
			req.off("close", onClose);
		};
		req.once("response", onResponse);
		req.once("connect", onConnect);
		req.once("error", onError);
		req.once("phase-timeout", onTimeout);
		req.once("close", onClose);
		requests.set(clientRequestId, () => onTimeout("connection-terminated"));
	});
	const expectedLength = contentLength(headers);
	(body ? sendRequestBody(req, body, trailers, () => resStarted, expectedLength) : endRequest(req)).then(() => transmit.ok(), (err) => transmit.err(err));
	let res;
	try {
		res = await response;
	} catch (err) {
		req.destroy();
		throw err;
	}
	req.on("error", () => {});
	if (betweenBytesTimeoutNs) res.setTimeout(msecs(betweenBytesTimeoutNs), () => {
		res.destroy(new HttpError("connection-read-timeout"));
	});
	const pass = new PassThrough();
	const web = Readable.toWeb(pass);
	const { port1: tx, port2: rx } = new MessageChannel();
	let isDropped = false;
	pass.once("close", () => {
		isDropped = !pass.readableEnded && !res.errored;
	});
	pipeline(res, pass).then(() => tx.postMessage({ val: toEntries(res.trailersDistinct || res.trailers || {}) })).catch((err) => {
		const error = isDropped ? new HttpError("connection-terminated") : HttpError.from(err);
		tx.postMessage({ err: error.payload });
	}).finally(() => tx.close());
	return {
		result: {
			statusCode: res.statusCode,
			headers: toEntries(res.headersDistinct),
			body: web,
			trailers: rx
		},
		transferable: [web, rx]
	};
}
function handleHttpServerStop({ serverId }) {
	const srv = servers.get(serverId);
	if (!srv) throw new Error(`No such server: ${serverId}`);
	srv.pending.push(null);
	return serverId;
}
async function handleHttpServerClose({ serverId }) {
	const srv = servers.get(serverId);
	if (!srv) throw new Error(`No such server: ${serverId}`);
	await new Promise((resolve) => srv.server.close(resolve));
	servers.delete(serverId);
	return serverId;
}
async function sendRequestBody(req, body, trailers, resStarted, expectedLength) {
	try {
		req.flushHeaders();
		await pipeline(validateRequestBody(Readable.fromWeb(body), expectedLength), req, { end: false });
		const fields = await recvTrailers(trailers);
		if (fields) req.addTrailers(toObject(fields));
		await endRequest(req);
	} catch (err) {
		if (!resStarted()) req.destroy(err);
		throw err;
	}
}
async function* validateRequestBody(body, expectedLength) {
	let bytes = 0n;
	for await (const chunk of body) {
		bytes += BigInt(chunk.byteLength);
		if (expectedLength !== null && bytes > expectedLength) throw new HttpError("HTTP-request-body-size", void 0, bytes);
		yield chunk;
	}
	if (expectedLength !== null && bytes < expectedLength) throw new HttpError("HTTP-request-body-size", void 0, bytes);
}
function endRequest(req) {
	return new Promise((resolve, reject) => {
		let settled = false;
		const settle = (fn, value) => {
			if (settled) return;
			settled = true;
			req.off("error", onError);
			req.off("close", onClose);
			fn(value);
		};
		const onError = (err) => settle(reject, err);
		const onClose = () => settle(reject, new HttpError("connection-terminated"));
		req.once("error", onError);
		req.once("close", onClose);
		try {
			req.end(() => settle(resolve, void 0));
		} catch (err) {
			settle(reject, err);
		}
	});
}
function transmitReporter(port) {
	let settled = false;
	const send = (msg) => {
		if (settled || !port) return;
		settled = true;
		port.postMessage(msg);
		port.close();
	};
	return {
		ok() {
			send({ val: void 0 });
		},
		err(err) {
			send({ err: HttpError.from(err).payload });
		}
	};
}
async function recvTrailers(port) {
	if (!port) return null;
	return new Promise((resolve, reject) => {
		port.once("message", ({ val, err }) => {
			port.close();
			if (err) reject(err);
			else resolve(val);
		});
	});
}
const msecs = (time) => {
	return typeof time === "bigint" ? Number((time + 999999n) / 1000000n) : Math.ceil(time / 1e6);
};
const decoder = new TextDecoder();
const contentLength = (entries) => {
	const entry = entries.findLast(([name]) => name.toLowerCase() === "content-length");
	if (!entry) return null;
	const value = decoder.decode(entry[1]);
	return /^\d+$/.test(value) ? BigInt(value) : null;
};
const toObject = (entries) => {
	return Object.fromEntries(entries.map(([key, val]) => [key, decoder.decode(val)]));
};
const encoder = new TextEncoder();
const toEntries = (obj) => {
	return Object.entries(obj).flatMap(([k, v]) => Array.isArray(v) ? v.map((val) => [k, encoder.encode(val)]) : [[k, encoder.encode(v)]]);
};
export {};
