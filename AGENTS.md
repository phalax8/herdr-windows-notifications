# AGENTS.md — herdr-windows-notification

## Worktrees y trabajo en paralelo

- Implementa cada tarea de una spec en su propio worktree y su propia rama, salvo que ya estés en uno o la persona pida trabajar en su copia.
- Paraleliza solo si la persona lo pide, y solo lo que `newcoder spec plan` da como paralelizable.
- Integra las ramas de una en una, con los tests después de cada una. Ante un conflicto o un fallo, para y pregunta.
- El procedimiento completo está en la skill `newcoder-parallel`.
