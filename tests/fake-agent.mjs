// Agente simulado: anuncia su estado a herdr-app (OSC 7501) para provocar sus notificaciones.
// Uso, en una pestaña que no estés mirando: node tests/fake-agent.mjs [blocked|done]
const result = process.argv[2] === "blocked" ? "blocked:kind=question" : "done";
const report = (state) => process.stdout.write(`\x1b]7501;state=${state}:app=fake-agent\x1b\\`);

report("idle");
setTimeout(() => report("working"), 1500);
setTimeout(() => report(result), 6500);
setTimeout(() => process.exit(0), 12500);
