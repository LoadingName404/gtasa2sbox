---
modelo: qwen
esfuerzo: low
supervisa: sonnet
depende: [02c]
toca: [sbox/gtasa_mount/Code/Collision/SurfaceMap.cs]
---
> **ALTO:** esta tarea la ejecuta **Qwen** en local (ejecutor de la 01f), preparada y revisada por **Sonnet**. Si eres
> otro modelo, no la ejecutes (regla en `tareas/README.md`).

# Tarea 02n: tabla superficies del juego → surfaces de s&box

Escribe **un solo archivo**: `sbox/gtasa_mount/Code/Collision/SurfaceMap.cs`, copiando la plantilla de abajo. Una
línea por superficie de la lista. Elige el surface de s&box de la lista permitida que más se parezca. No agregues
clases, métodos ni `using`.

```csharp
// (la plantilla y las dos listas las pega el supervisor al preparar la tarea)
```

---

## Notas para el supervisor (Qwen no ve esto)
- Antes de lanzar: pegar arriba la plantilla real (una clase estática con un `switch` de nombre → surface), la lista
  de nombres de `surfinfo.dat` que sacó la 02c y la lista de surfaces de s&box disponibles.
- Verificar: compila en el editor (`read_console`), cubre todas las superficies, sin inventos. Anotar qué se
  corrigió a mano.

## Estado
- [ ] Plantilla y listas preparadas
- [ ] Ejecutada y revisada
