import assert from "node:assert/strict";
import { test } from "node:test";
import { buildPayload, encodePayload, markInternal, signature, takeInternal } from "../mods/windows-toast/payload.js";

const decode = (encoded) => JSON.parse(decodeURIComponent(encoded));

test("notificaciones-windows:R6.1 keeps special characters as they are", () => {
  const title = "\"a\" 'b' <b>&amp;</b> $(calc) `x` ñ 🚀";
  const body = "line 1\nline 2\tend\r\n%PATH% \\ ; | {0}";
  const encoded = encodePayload(buildPayload({ title, body }));
  assert.deepEqual(decode(encoded), { v: 1, title, body });
});

test("notificaciones-windows:R6.2 the encoded payload has nothing a shell could read", () => {
  const encoded = encodePayload(buildPayload({ title: "'; calc \"$(x)\" `n & | < > ^ ñ 🚀" }));
  assert.match(encoded, /^[A-Za-z0-9%._~!*()-]+$/);
});

test("notificaciones-windows:R6.4 drops what Windows can't show and keeps the rest", () => {
  const body = "a\u0000b\u0008c\u001bd\ufffee\uffff" + "f\ud800g\udc00h🚀";
  assert.equal(buildPayload({ title: "t", body }).body, "abcdefgh🚀");
});

test("cuts long texts without splitting an emoji", () => {
  const exact = "x".repeat(150);
  assert.equal(buildPayload({ title: exact }).title, exact);
  const cut = buildPayload({ title: "x".repeat(151), body: "y".repeat(2000) });
  assert.equal(cut.title, "x".repeat(149) + "…");
  assert.equal(cut.body.length, 900);
  assert.equal(buildPayload({ title: "x".repeat(148) + "🚀🚀" }).title, "x".repeat(148) + "…");
});

test("leaves out what is missing or empty", () => {
  assert.deepEqual(buildPayload({ title: "t" }), { v: 1, title: "t" });
  assert.deepEqual(buildPayload({ body: "b", title: " \n" }), { v: 1, body: "b" });
});

test("rejects a notification without text", () => {
  for (const props of [{}, { title: "", body: null }, { title: "\u0000\ud800" }, { title: 5 }]) {
    assert.throws(() => buildPayload(props), /no text/);
  }
});

test("rejects a payload that doesn't fit in the command line", () => {
  assert.ok(encodePayload(buildPayload({ title: "🚀".repeat(200), body: "🚀".repeat(900) })).length < 24000);
  assert.throws(() => encodePayload({ v: 1, title: "x".repeat(24000) }), /too long/);
});

test("the signature survives notify(), which may reorder or fill in fields", () => {
  const sent = { title: "t", action: { name: "agent.focus", args: { terminal: "t7", b: { y: 1, x: 2 } } } };
  const received = { action: { args: { b: { x: 2, y: 1 }, terminal: "t7" }, name: "agent.focus" }, body: "", level: "info", overlay: "o1", title: "t" };
  assert.equal(signature(sent), signature(received));
  assert.notEqual(signature(sent), signature({ ...sent, title: "other" }));
  assert.notEqual(signature(sent), signature({ ...sent, action: { name: "agent.focus", args: { terminal: "t8" } } }));
});

test("notificaciones-windows:R4.1 only a marked notification goes to the in-app toast", () => {
  assert.equal(takeInternal({ title: "not marked" }), false);
});

test("notificaciones-windows:R4.2 a mark works once", () => {
  markInternal({ title: "once" });
  assert.equal(takeInternal({ title: "once" }), true);
  assert.equal(takeInternal({ title: "once" }), false);
});

test("notificaciones-windows:R4.3 two equal notifications have a mark each", () => {
  markInternal({ title: "twice" });
  markInternal({ title: "twice" });
  assert.deepEqual([1, 2, 3].map(() => takeInternal({ title: "twice" })), [true, true, false]);
});

test("an unused mark expires", () => {
  markInternal({ title: "old" }, 1000);
  assert.equal(takeInternal({ title: "old" }, 6000), false);
});

test("notificaciones-windows:R5.1 sends the action with its arguments as JSON text", () => {
  const args = { terminal: "t7", note: "a \"b\" \\ ñ" };
  const { action } = decode(encodePayload(buildPayload({ title: "t", action: { name: "agent.focus", args } })));
  assert.equal(action.name, "agent.focus");
  assert.deepEqual(JSON.parse(action.args), args);
  assert.deepEqual(buildPayload({ title: "t", action: { name: "app.help", args: {} } }).action, { name: "app.help" });
});

test("notificaciones-windows:R5.4 sends no action when there is none", () => {
  for (const action of [undefined, null, {}, { name: "" }, { args: { a: 1 } }]) {
    assert.deepEqual(buildPayload({ title: "t", action }), { v: 1, title: "t" });
  }
});
